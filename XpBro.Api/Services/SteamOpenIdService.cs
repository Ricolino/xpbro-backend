using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.WebUtilities;

namespace XpBro.Api.Services;

public sealed class SteamOpenIdService(
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    IDataProtectionProvider dataProtectionProvider) : ISteamOpenIdService
{
    private const string AuthorizationEndpoint = "https://steamcommunity.com/openid/login";
    private const string SteamIdPrefix = "https://steamcommunity.com/openid/id/";
    private const string OpenIdNamespace = "http://specs.openid.net/auth/2.0";
    private static readonly TimeSpan AuthorizationStateLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ResponseNonceLifetime = TimeSpan.FromMinutes(10);

    private readonly string _returnUrl = configuration["Steam:OpenIdReturnUrl"] ?? string.Empty;
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient();
    private readonly IDataProtector _stateProtector =
        dataProtectionProvider.CreateProtector("XpBro.SteamOpenId.State.v1");

    public bool IsConfigured =>
        Uri.TryCreate(_returnUrl, UriKind.Absolute, out Uri? returnUri) &&
        string.IsNullOrEmpty(returnUri.UserInfo) &&
        string.IsNullOrEmpty(returnUri.Query) &&
        string.IsNullOrEmpty(returnUri.Fragment) &&
        string.Equals(returnUri.AbsolutePath, "/api/steam/callback", StringComparison.Ordinal) &&
        (returnUri.Scheme == Uri.UriSchemeHttps ||
         (returnUri.Scheme == Uri.UriSchemeHttp && returnUri.Host == "localhost"));

    public SteamAuthorizationRequest CreateAuthorizationRequest(Guid userId)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Steam OpenID is not configured.");
        }

        string nonce = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.Add(AuthorizationStateLifetime);
        string protectedState = _stateProtector.Protect(
            JsonSerializer.Serialize(new ProtectedState(userId, nonce, expiresAt)));
        string returnUrl = QueryHelpers.AddQueryString(_returnUrl, "state", protectedState);
        Uri callbackUri = new(_returnUrl);
        string realm = callbackUri.GetLeftPart(UriPartial.Authority) + "/";

        Dictionary<string, string?> parameters = new()
        {
            ["openid.ns"] = OpenIdNamespace,
            ["openid.mode"] = "checkid_setup",
            ["openid.return_to"] = returnUrl,
            ["openid.realm"] = realm,
#pragma warning disable S5332 // OpenID 2.0 requires HTTP-valued identifier URIs.
            ["openid.identity"] = "http://specs.openid.net/auth/2.0/identifier_select",
            ["openid.claimed_id"] = "http://specs.openid.net/auth/2.0/identifier_select"
#pragma warning restore S5332
        };

        return new SteamAuthorizationRequest(
            QueryHelpers.AddQueryString(AuthorizationEndpoint, parameters),
            nonce);
    }

    public SteamAuthorizationState ValidateState(string state, string nonce)
    {
        ProtectedState? protectedState;

        try
        {
            string json = _stateProtector.Unprotect(state);
            protectedState = JsonSerializer.Deserialize<ProtectedState>(json);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException("Steam authorization state is invalid.", exception);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("Steam authorization state is invalid.", exception);
        }

        if (protectedState is null ||
            protectedState.ExpiresAt <= DateTimeOffset.UtcNow ||
            string.IsNullOrWhiteSpace(protectedState.Nonce) ||
            string.IsNullOrWhiteSpace(nonce) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(protectedState.Nonce),
                Encoding.UTF8.GetBytes(nonce)))
        {
            throw new InvalidOperationException("Steam authorization state is invalid or expired.");
        }

        return new SteamAuthorizationState(protectedState.UserId);
    }

    public async Task<string> CompleteAuthorization(
        IReadOnlyDictionary<string, string> openIdParameters,
        string state,
        CancellationToken cancellationToken)
    {
        string mode = GetRequiredParameter(openIdParameters, "openid.mode");
        string claimedId = GetRequiredParameter(openIdParameters, "openid.claimed_id");
        string identity = GetRequiredParameter(openIdParameters, "openid.identity");
        string responseNonce = GetRequiredParameter(openIdParameters, "openid.response_nonce");
        string endpoint = GetRequiredParameter(openIdParameters, "openid.op_endpoint");
        string returnTo = GetRequiredParameter(openIdParameters, "openid.return_to");
        string signedFields = GetRequiredParameter(openIdParameters, "openid.signed");

        if (mode != "id_res" ||
            GetRequiredParameter(openIdParameters, "openid.ns") != OpenIdNamespace ||
            endpoint != AuthorizationEndpoint ||
            !string.Equals(identity, claimedId, StringComparison.Ordinal) ||
            !IsValidSteamId(claimedId, out string steamId) ||
            !IsValidReturnUrl(returnTo, state) ||
            !HasRequiredSignedFields(signedFields))
        {
            throw new InvalidOperationException("Steam returned an invalid OpenID assertion.");
        }

        ValidateResponseNonce(responseNonce);

        Dictionary<string, string> verificationParameters = openIdParameters.ToDictionary(
            parameter => parameter.Key,
            parameter => parameter.Value,
            StringComparer.Ordinal);
        verificationParameters["openid.mode"] = "check_authentication";

        using HttpRequestMessage request = new(HttpMethod.Post, AuthorizationEndpoint)
        {
            Content = new FormUrlEncodedContent(verificationParameters)
        };

        using HttpResponseMessage response = await _httpClient.SendAsync(
            request,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"Steam OpenID verification failed with status {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        string responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        bool isValid = responseBody
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains("is_valid:true", StringComparer.Ordinal);

        if (!isValid)
        {
            throw new InvalidOperationException("Steam did not validate the OpenID assertion.");
        }

        return steamId;
    }

    private bool IsValidReturnUrl(string returnTo, string state)
    {
        string expectedReturnUrl = QueryHelpers.AddQueryString(_returnUrl, "state", state);

        return Uri.TryCreate(returnTo, UriKind.Absolute, out Uri? actualUri) &&
               Uri.TryCreate(expectedReturnUrl, UriKind.Absolute, out Uri? expectedUri) &&
               string.IsNullOrEmpty(actualUri.UserInfo) &&
               string.IsNullOrEmpty(actualUri.Fragment) &&
               string.Equals(actualUri.Scheme, expectedUri.Scheme, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(actualUri.Authority, expectedUri.Authority, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(actualUri.AbsolutePath, expectedUri.AbsolutePath, StringComparison.Ordinal) &&
               string.Equals(actualUri.Query, expectedUri.Query, StringComparison.Ordinal);
    }

    private static bool IsValidSteamId(string claimedId, out string steamId)
    {
        steamId = string.Empty;

        if (!claimedId.StartsWith(SteamIdPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        string candidate = claimedId[SteamIdPrefix.Length..];

        if (candidate.Length != 17 || !candidate.All(char.IsAsciiDigit))
        {
            return false;
        }

        steamId = candidate;
        return true;
    }

    private static bool HasRequiredSignedFields(string signedFields)
    {
        HashSet<string> signed = signedFields.Split(',').ToHashSet(StringComparer.Ordinal);

        return signed.Contains("op_endpoint") &&
               signed.Contains("claimed_id") &&
               signed.Contains("identity") &&
               signed.Contains("return_to") &&
               signed.Contains("response_nonce");
    }

    private static void ValidateResponseNonce(string responseNonce)
    {
        int timestampEnd = responseNonce.IndexOf('Z');

        if (timestampEnd < 0 ||
            !DateTimeOffset.TryParse(
                responseNonce[..(timestampEnd + 1)],
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset issuedAt))
        {
            throw new InvalidOperationException("Steam returned an invalid OpenID nonce.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        if (issuedAt > now.AddMinutes(1) || now - issuedAt > ResponseNonceLifetime)
        {
            throw new InvalidOperationException("Steam returned an expired OpenID nonce.");
        }
    }

    private static string GetRequiredParameter(
        IReadOnlyDictionary<string, string> parameters,
        string name)
    {
        return parameters.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new InvalidOperationException("Steam returned an incomplete OpenID assertion.");
    }

    private sealed record ProtectedState(
        Guid UserId,
        string Nonce,
        DateTimeOffset ExpiresAt);
}
