using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace XpBro.Api.Services;

public sealed class XboxOAuthService(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    IDataProtectionProvider dataProtectionProvider) : IXboxOAuthService
{
    private const string AuthorizationEndpoint =
        "https://login.microsoftonline.com/consumers/oauth2/v2.0/authorize";
    private const string TokenEndpoint =
        "https://login.microsoftonline.com/consumers/oauth2/v2.0/token";
    private const string XboxUserAuthEndpoint =
        "https://user.auth.xboxlive.com/user/authenticate";
    private const string XboxXstsEndpoint =
        "https://xsts.auth.xboxlive.com/xsts/authorize";
    private const string XboxProfileEndpoint =
        "https://profile.xboxlive.com/users/me/profile/settings";
    private const string Scope = "XboxLive.signin";
    private static readonly TimeSpan AuthorizationStateLifetime = TimeSpan.FromMinutes(10);
    // Xbox auth expects PascalCase; JsonContent defaults to web camelCase.
    private static readonly JsonSerializerOptions XboxJsonSerializerOptions = new()
    {
        PropertyNamingPolicy = null
    };

    private readonly string _clientId = configuration["Xbox:ClientId"] ?? string.Empty;
    private readonly string _clientSecret = configuration["Xbox:ClientSecret"] ?? string.Empty;
    private readonly string _redirectUri = configuration["Xbox:RedirectUri"] ?? string.Empty;
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient();
    private readonly IDataProtector _stateProtector =
        dataProtectionProvider.CreateProtector("XpBro.XboxOAuth.State.v1");

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_clientId) &&
        !string.IsNullOrWhiteSpace(_clientSecret) &&
        Uri.TryCreate(_redirectUri, UriKind.Absolute, out Uri? redirectUri) &&
        (redirectUri.Scheme == Uri.UriSchemeHttps ||
         redirectUri.Host == "localhost");

    public XboxAuthorizationRequest CreateAuthorizationRequest(Guid userId)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Xbox OAuth is not configured.");
        }

        string nonce = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        string codeVerifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        string codeChallenge = WebEncoders.Base64UrlEncode(
            SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));

        ProtectedState state = new(
            userId,
            nonce,
            codeVerifier,
            DateTimeOffset.UtcNow.Add(AuthorizationStateLifetime));
        string protectedState = _stateProtector.Protect(JsonSerializer.Serialize(state));

        Dictionary<string, string?> parameters = new()
        {
            ["client_id"] = _clientId,
            ["response_type"] = "code",
            ["redirect_uri"] = _redirectUri,
            ["response_mode"] = "query",
            ["scope"] = Scope,
            ["prompt"] = "select_account",
            ["state"] = protectedState,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        };

        return new XboxAuthorizationRequest(
            QueryHelpers.AddQueryString(AuthorizationEndpoint, parameters),
            nonce);
    }

    public XboxAuthorizationState ValidateState(string state, string nonce)
    {
        ProtectedState? protectedState;

        try
        {
            string json = _stateProtector.Unprotect(state);
            protectedState = JsonSerializer.Deserialize<ProtectedState>(json);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException("Xbox authorization state is invalid.", exception);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Xbox authorization state is invalid.", exception);
        }

        if (protectedState is null ||
            protectedState.ExpiresAt <= DateTimeOffset.UtcNow ||
            string.IsNullOrWhiteSpace(protectedState.Nonce) ||
            string.IsNullOrWhiteSpace(protectedState.CodeVerifier) ||
            string.IsNullOrWhiteSpace(nonce) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(protectedState.Nonce),
                Encoding.UTF8.GetBytes(nonce)))
        {
            throw new InvalidOperationException("Xbox authorization state is invalid or expired.");
        }

        return new XboxAuthorizationState(protectedState.UserId, protectedState.CodeVerifier);
    }

    public async Task<XboxProfileIdentity> CompleteAuthorization(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken)
    {
        string microsoftAccessToken = await GetMicrosoftAccessToken(
            code,
            codeVerifier,
            cancellationToken);
        XboxTokenResponse userToken = await AuthenticateWithXbox(
            microsoftAccessToken,
            cancellationToken);
        if (string.IsNullOrWhiteSpace(userToken.Token))
        {
            throw new JsonException("Xbox user authentication did not return a token.");
        }

        XboxTokenResponse xstsToken = await AuthorizeWithXsts(
            userToken.Token,
            cancellationToken);
        if (string.IsNullOrWhiteSpace(xstsToken.Token))
        {
            throw new JsonException("Xbox XSTS authorization did not return a token.");
        }

        string userHash = xstsToken.DisplayClaims?.Users.FirstOrDefault()?.UserHash
            ?? throw new JsonException("Xbox XSTS response did not contain a user hash.");

        return await GetXboxProfile(
            userHash,
            xstsToken.Token,
            cancellationToken);
    }

    private async Task<string> GetMicrosoftAccessToken(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, TokenEndpoint)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["redirect_uri"] = _redirectUri,
                ["code_verifier"] = codeVerifier,
                ["scope"] = Scope
            })
        };

        MicrosoftTokenResponse response = await SendJsonRequest<MicrosoftTokenResponse>(
            request,
            cancellationToken);

        return !string.IsNullOrWhiteSpace(response.AccessToken)
            ? response.AccessToken
            : throw new JsonException("Microsoft token response did not contain an access token.");
    }

#pragma warning disable S5332 // Xbox Live requires HTTP-valued relying-party identifiers.
    private async Task<XboxTokenResponse> AuthenticateWithXbox(
        string microsoftAccessToken,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, XboxUserAuthEndpoint)
        {
            Content = JsonContent.Create(new
            {
                Properties = new
                {
                    AuthMethod = "RPS",
                    SiteName = "user.auth.xboxlive.com",
                    RpsTicket = $"d={microsoftAccessToken}"
                },
                RelyingParty = "http://auth.xboxlive.com",
                TokenType = "JWT"
            }, options: XboxJsonSerializerOptions)
        };
        request.Headers.Add("X-Xbl-Contract-Version", "1");

        return await SendJsonRequest<XboxTokenResponse>(request, cancellationToken);
    }
#pragma warning restore S5332

#pragma warning disable S5332 // Xbox Live requires HTTP-valued relying-party identifiers.
    private async Task<XboxTokenResponse> AuthorizeWithXsts(
        string xboxUserToken,
        CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, XboxXstsEndpoint)
        {
            Content = JsonContent.Create(new
            {
                Properties = new
                {
                    SandboxId = "RETAIL",
                    UserTokens = new[] { xboxUserToken }
                },
                RelyingParty = "http://xboxlive.com",
                TokenType = "JWT"
            }, options: XboxJsonSerializerOptions)
        };
        request.Headers.Add("X-Xbl-Contract-Version", "1");

        return await SendJsonRequest<XboxTokenResponse>(request, cancellationToken);
    }
#pragma warning restore S5332

    private async Task<XboxProfileIdentity> GetXboxProfile(
        string userHash,
        string xstsToken,
        CancellationToken cancellationToken)
    {
        UriBuilder uri = new(XboxProfileEndpoint)
        {
            Query = "settings=Gamertag,ModernGamertag,ModernGamertagSuffix"
        };

        using HttpRequestMessage request = new(HttpMethod.Get, uri.Uri);
        request.Headers.TryAddWithoutValidation(
            "Authorization",
            $"XBL3.0 x={userHash};{xstsToken}");
        request.Headers.Add("X-Xbl-Contract-Version", "3");

        XboxProfileResponse response = await SendJsonRequest<XboxProfileResponse>(
            request,
            cancellationToken);
        XboxProfileUser profile = response.ProfileUsers?.FirstOrDefault()
            ?? throw new JsonException("Xbox profile response did not contain a user.");
        string xuid = profile.Id ?? string.Empty;
        string gamertag = profile.Settings?
            .FirstOrDefault(setting => setting.Id == "Gamertag")?.Value
            ?? profile.Settings?
                .FirstOrDefault(setting => setting.Id == "ModernGamertag")?.Value
            ?? string.Empty;

        if (!ulong.TryParse(xuid, out _) || string.IsNullOrWhiteSpace(gamertag))
        {
            throw new JsonException("Xbox profile response did not contain a valid XUID and Gamertag.");
        }

        return new XboxProfileIdentity(xuid, gamertag);
    }

    private async Task<TResponse> SendJsonRequest<TResponse>(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _httpClient.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            long? xboxErrorCode = null;
            JsonException? parseException = null;

            if (response.Content.Headers.ContentLength != 0)
            {
                try
                {
                    using Stream responseStream = await response.Content.ReadAsStreamAsync(
                        cancellationToken);
                    using JsonDocument errorResponse = await JsonDocument.ParseAsync(
                        responseStream,
                        cancellationToken: cancellationToken);

                    if (errorResponse.RootElement.TryGetProperty("XErr", out JsonElement xerr) &&
                        xerr.TryGetInt64(out long parsedErrorCode))
                    {
                        xboxErrorCode = parsedErrorCode;
                    }
                }
                catch (JsonException exception)
                {
                    parseException = exception;
                }
            }

            Uri? requestUri = request.RequestUri;
            string endpoint = requestUri is null
                ? "unknown endpoint"
                : $"{requestUri.Host}{requestUri.AbsolutePath}";
            string xboxError = xboxErrorCode is long code
                ? $" Xbox error code: {code}."
                : string.Empty;

            throw new HttpRequestException(
                $"Request to {endpoint} failed with status {(int)response.StatusCode} " +
                $"({response.StatusCode}).{xboxError}",
                parseException,
                response.StatusCode);
        }

        return await response.Content.ReadFromJsonAsync<TResponse>(
                   cancellationToken: cancellationToken)
               ?? throw new JsonException("Xbox API returned an empty response.");
    }

    private sealed record ProtectedState(
        Guid UserId,
        string Nonce,
        string CodeVerifier,
        DateTimeOffset ExpiresAt);

    private sealed class MicrosoftTokenResponse
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; init; } = string.Empty;
    }

    private sealed class XboxTokenResponse
    {
        [JsonPropertyName("Token")]
        public string Token { get; init; } = string.Empty;

        [JsonPropertyName("DisplayClaims")]
        public XboxDisplayClaims? DisplayClaims { get; init; }
    }

    private sealed class XboxDisplayClaims
    {
        [JsonPropertyName("xui")]
        public List<XboxUserClaim> Users { get; init; } = [];
    }

    private sealed class XboxUserClaim
    {
        [JsonPropertyName("uhs")]
        public string? UserHash { get; init; }
    }

    private sealed class XboxProfileResponse
    {
        [JsonPropertyName("profileUsers")]
        public List<XboxProfileUser>? ProfileUsers { get; init; }
    }

    private sealed class XboxProfileUser
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("settings")]
        public List<XboxProfileSetting>? Settings { get; init; }
    }

    private sealed class XboxProfileSetting
    {
        [JsonPropertyName("id")]
        public string? Id { get; init; }

        [JsonPropertyName("value")]
        public string? Value { get; init; }
    }
}
