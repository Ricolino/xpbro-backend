using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using Npgsql;
using XpBro.Api.Dtos;
using XpBro.Api.Services;
using XpBro.Models.Games;
using XpBro.Models.Users;
using XpBro.RepoInterfaces;

namespace XpBro.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/steam")]
public sealed class SteamController(
    IUserRepository users,
    ICurrentUserService currentUser,
    IPlatformsRepository platforms,
    IGamesRepository games,
    ISteamOpenIdService steamOpenId,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<SteamController> logger) : ControllerBase
{
    private const string NonceCookieName = ".XpBro.SteamConnectNonce";
    private readonly HttpClient _httpClient = httpClientFactory.CreateClient();
    private readonly string _apiKey = configuration["Steam:ApiKey"] ?? string.Empty;

    [HttpGet("profile")]
    public async Task<ActionResult<GetSteamProfileResponse>> GetProfile()
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user == null)
        {
            return NotFound();
        }

        Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");
        string steamId = await GetSteamId(userId);
        (int importedGamesCount, DateTimeOffset? lastSyncAt) = await games.GetUserGamesStats(
            userId,
            steamPlatformId);

        if (string.IsNullOrWhiteSpace(steamId))
        {
            return Ok(new GetSteamProfileResponse
            {
                Configured = false,
                ImportedGamesCount = importedGamesCount,
                LastSyncAt = lastSyncAt
            });
        }

        SteamPlayer? player = await GetPlayerAsync(steamId);
        SteamOwnedGamesResponse? library = player is null
            ? null
            : await GetOwnedGamesAsync(steamId);

        return Ok(ToProfileResponse(
            steamId,
            player,
            library?.GameCount ?? library?.Games?.Count ?? 0,
            importedGamesCount,
            lastSyncAt,
            connected: true));
    }

    [HttpPost("connect")]
    public async Task<ActionResult<ConnectSteamResponse>> Connect()
    {
        Guid userId = currentUser.UserId();
        User? user = await users.GetById(userId);

        if (user is null)
        {
            return NotFound();
        }

        if (!user.IsActive)
        {
            return Forbid();
        }

        if (!steamOpenId.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                "Steam account connection is not configured.");
        }

        SteamAuthorizationRequest authorization = steamOpenId.CreateAuthorizationRequest(userId);

        Response.Cookies.Append(
            NonceCookieName,
            authorization.Nonce,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/api/steam/callback"
            });
        Response.Headers.CacheControl = "no-store";

        return Ok(new ConnectSteamResponse
        {
            AuthorizationUrl = authorization.Url
        });
    }

    #pragma warning disable S6932 // Steam OpenID uses provider-defined dotted query parameter names.
    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(CancellationToken cancellationToken)
    {
        string state = Request.Query["state"].ToString();
        string nonce = Request.Cookies[NonceCookieName] ?? string.Empty;
        Response.Cookies.Delete(
            NonceCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Path = "/api/steam/callback"
            });

        SteamAuthorizationState authorizationState;

        try
        {
            authorizationState = steamOpenId.ValidateState(state, nonce);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "Steam account connection returned invalid state.");
            return RedirectToProfile("error");
        }
        if (Request.Query["openid.mode"] == "cancel")
        {
            return RedirectToProfile("cancelled");
        }

        try
        {
            Dictionary<string, string> openIdParameters = GetOpenIdParameters(Request.Query);
            string steamId = await steamOpenId.CompleteAuthorization(
                openIdParameters,
                state,
                cancellationToken);

            User? user = await users.GetById(authorizationState.UserId);

            if (user is null || !user.IsActive)
            {
                return RedirectToProfile("error");
            }

            Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");
            Guid? linkedUserId = await platforms.GetUserIdByExternalUserId(
                steamPlatformId,
                steamId);

            if (linkedUserId.HasValue && linkedUserId.Value != user.Id)
            {
                return RedirectToProfile("already-linked");
            }

            SteamPlayer? player = await GetPlayerAsync(steamId);
            try
            {
                await platforms.SaveExternalAccount(
                    user.Id,
                    steamPlatformId,
                    steamId,
                    player?.PersonaName ?? string.Empty);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                logger.LogWarning(
                    exception,
                    "Steam account is already linked to another XPBRO account.");
                return RedirectToProfile("already-linked");
            }

            return RedirectToProfile("connected");
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "Steam account authorization could not be verified.");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Steam OpenID verification request failed.");
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Steam OpenID verification request timed out.");
        }

        return RedirectToProfile("error");
    }
    #pragma warning restore S6932

    [HttpGet("connection-test")]
    public async Task<ActionResult<TestSteamConnectionResponse>> TestConnection()
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user == null)
        {
            return NotFound();
        }

        TestSteamConnectionResponse response = new();
        string steamId = await GetSteamId(userId);

        if (string.IsNullOrWhiteSpace(steamId))
        {
            return Ok(response);
        }

        SteamPlayer? player = await GetPlayerAsync(steamId, response);

        if (player is null)
        {
            return Ok(response);
        }

        response.UserExists = true;
        response.ProfileAccessible = true;
        response.PersonaName = player.PersonaName;
        response.AvatarUrl = player.AvatarFull;
        response.ProfileUrl = player.ProfileUrl;
        response.Visibility = player.CommunityVisibilityState;

        SteamOwnedGamesResponse? library = await GetOwnedGamesAsync(steamId, response);
        Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");
        (int importedGamesCount, _) = await games.GetUserGamesStats(userId, steamPlatformId);
        response.ImportedGamesCount = importedGamesCount;

        if (library?.Games is not null)
        {
            response.GamesCount = library.GameCount ?? library.Games?.Count ?? 0;
            response.Success = true;
        }

        return Ok(response);
    }

    [HttpPost("sync")]
    public async Task<ActionResult<SyncSteamLibraryResponse>> SyncLibrary()
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user == null)
        {
            return NotFound();
        }

        string steamId = await GetSteamId(userId);

        if (string.IsNullOrWhiteSpace(steamId))
        {
            return BadRequest("Steam ID is not configured.");
        }

        SteamOwnedGamesResponse? library = await GetOwnedGamesAsync(steamId);

        if (library?.Games is null)
        {
            return BadRequest("The Steam profile is private or the library is unavailable.");
        }

        Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");
        List<Game> steamGames = [.. library.Games
            .Where(game => game.AppId > 0 && !string.IsNullOrWhiteSpace(game.Name))
            .Select(ToGame)];

        (_, int totalGamesCount) = await games.SyncUserGames(
            userId,
            steamPlatformId,
            steamGames);

        return Ok(new SyncSteamLibraryResponse
        {
            GamesCount = library.GameCount ?? steamGames.Count,
            ImportedGamesCount = totalGamesCount,
            LastSyncAt = DateTimeOffset.UtcNow
        });
    }

    private async Task<string> GetSteamId(Guid userId)
    {
        Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");
        return await platforms.GetExternalUserId(userId, steamPlatformId);
    }

    private async Task<SteamPlayer?> GetPlayerAsync(
        string steamId,
        TestSteamConnectionResponse? connectionResponse = null)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            logger.LogError("Steam API key is not configured.");
            return null;
        }

        string requestUri = $"https://api.steampowered.com/ISteamUser/GetPlayerSummaries/v0002/?key={Uri.EscapeDataString(_apiKey)}&steamids={Uri.EscapeDataString(steamId)}";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(requestUri);

            connectionResponse?.ApiReachable = true;

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            SteamPlayerSummaryResponse? result = await response.Content.ReadFromJsonAsync<SteamPlayerSummaryResponse>();
            return result?.Response?.Players?.FirstOrDefault();
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Unable to reach Steam for user {SteamId}", steamId);
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Steam request timed out for user {SteamId}", steamId);
        }

        return null;
    }

    private async Task<SteamOwnedGamesResponse?> GetOwnedGamesAsync(
        string steamId,
        TestSteamConnectionResponse? connectionResponse = null)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            logger.LogError("Steam API key is not configured.");
            return null;
        }

        string requestUri = $"https://api.steampowered.com/IPlayerService/GetOwnedGames/v0001/?key={Uri.EscapeDataString(_apiKey)}&steamid={Uri.EscapeDataString(steamId)}&include_appinfo=1&include_played_free_games=1&format=json";

        try
        {
            using HttpResponseMessage response = await _httpClient.GetAsync(requestUri);

            connectionResponse?.ApiReachable = true;

            if (response.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            SteamOwnedGamesEnvelope? result = await response.Content.ReadFromJsonAsync<SteamOwnedGamesEnvelope>();
            return result?.Response;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Unable to reach Steam library for user {SteamId}", steamId);
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Steam library request timed out for user {SteamId}", steamId);
        }

        return null;
    }

    private static GetSteamProfileResponse ToProfileResponse(
        string steamId,
        SteamPlayer? player,
        int gamesCount,
        int importedGamesCount,
        DateTimeOffset? lastSyncAt,
        bool connected)
    {
        return new GetSteamProfileResponse
        {
            SteamId = steamId,
            Configured = true,
            Connected = connected,
            GamesCount = gamesCount,
            ImportedGamesCount = importedGamesCount,
            LastSyncAt = lastSyncAt,
            PersonaName = player?.PersonaName ?? string.Empty,
            AvatarUrl = player?.AvatarFull ?? string.Empty,
            ProfileUrl = player?.ProfileUrl ?? string.Empty,
            Visibility = player?.CommunityVisibilityState ?? 0
        };
    }

    private IActionResult RedirectToProfile(string status)
    {
        string? frontendUrl = configuration["Frontend:Url"];

        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out Uri? frontendUri))
        {
            logger.LogError("Frontend:Url is missing or invalid for the Steam callback.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        bool isSecureOrigin = frontendUri.Scheme == Uri.UriSchemeHttps;
        bool isLocalDevelopmentOrigin =
            frontendUri.Scheme == Uri.UriSchemeHttp &&
            frontendUri.Host == "localhost";

        if (!isSecureOrigin && !isLocalDevelopmentOrigin)
        {
            logger.LogError("Frontend:Url is missing or invalid for the Steam callback.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        Uri profileUri = new(
            frontendUri,
            $"profile?steam={Uri.EscapeDataString(status)}");

        return Redirect(profileUri.ToString());
    }

    private static Dictionary<string, string> GetOpenIdParameters(IQueryCollection query)
    {
        Dictionary<string, string> parameters = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, StringValues> parameter in query)
        {
            if (!parameter.Key.StartsWith("openid.", StringComparison.Ordinal))
            {
                continue;
            }

            if (parameter.Value.Count != 1)
            {
                throw new InvalidOperationException("Steam returned duplicate OpenID parameters.");
            }

            parameters.Add(parameter.Key, parameter.Value.ToString());
        }

        return parameters;
    }

    private static Game ToGame(SteamOwnedGame steamGame)
    {
        return new Game
        {
            Id = Guid.NewGuid(),
            ExternalGameId = steamGame.AppId.ToString(),
            Name = steamGame.Name,
            ImageUrl = $"https://cdn.cloudflare.steamstatic.com/steam/apps/{steamGame.AppId}/header.jpg",
            PlaytimeMinutes = steamGame.PlaytimeForever,
            Metadata = JsonSerializer.Serialize(steamGame)
        };
    }

    private sealed class SteamPlayerSummaryResponse
    {
        [JsonPropertyName("response")]
        public SteamPlayerSummary? Response { get; set; }
    }

    private sealed class SteamPlayerSummary
    {
        [JsonPropertyName("players")]
        public List<SteamPlayer>? Players { get; set; }
    }

    private sealed class SteamPlayer
    {
        [JsonPropertyName("steamid")]
        public string SteamId { get; set; } = string.Empty;

        [JsonPropertyName("personaname")]
        public string PersonaName { get; set; } = string.Empty;

        [JsonPropertyName("profileurl")]
        public string ProfileUrl { get; set; } = string.Empty;

        [JsonPropertyName("avatar")]
        public string Avatar { get; set; } = string.Empty;

        [JsonPropertyName("avatarmedium")]
        public string AvatarMedium { get; set; } = string.Empty;

        [JsonPropertyName("avatarfull")]
        public string AvatarFull { get; set; } = string.Empty;

        [JsonPropertyName("communityvisibilitystate")]
        public int CommunityVisibilityState { get; set; }
    }

    private sealed class SteamOwnedGamesEnvelope
    {
        [JsonPropertyName("response")]
        public SteamOwnedGamesResponse? Response { get; set; }
    }

    private sealed class SteamOwnedGamesResponse
    {
        [JsonPropertyName("game_count")]
        public int? GameCount { get; set; }

        [JsonPropertyName("games")]
        public List<SteamOwnedGame>? Games { get; set; }
    }

    private sealed class SteamOwnedGame
    {
        [JsonPropertyName("appid")]
        public int AppId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("playtime_forever")]
        public int PlaytimeForever { get; set; }

        [JsonPropertyName("img_icon_url")]
        public string? IconUrl { get; set; }
    }
}
