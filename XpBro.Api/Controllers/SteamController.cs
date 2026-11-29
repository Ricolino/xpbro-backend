using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<SteamController> logger) : ControllerBase
{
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
        string steamId = await platforms.GetExternalUserName(userId, steamPlatformId);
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
            lastSyncAt));
    }

    [HttpPut("steam-id")]
    public async Task<IActionResult> SaveSteamId([FromBody] SaveSteamIdRequest request)
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user == null)
        {
            return NotFound();
        }

        string steamId = request.SteamId.Trim();

        if (steamId.Length != 17 || !ulong.TryParse(steamId, out _))
        {
            return BadRequest("A valid Steam ID is required.");
        }

        Guid steamPlatformId = await platforms.GetPlatformIdBySlug("steam");

        await platforms.SaveExternalUserName(userId, steamPlatformId, steamId);

        return NoContent();
    }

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
        return await platforms.GetExternalUserName(userId, steamPlatformId);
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
        DateTimeOffset? lastSyncAt)
    {
        return new GetSteamProfileResponse
        {
            SteamId = steamId,
            Configured = true,
            Connected = player is not null,
            GamesCount = gamesCount,
            ImportedGamesCount = importedGamesCount,
            LastSyncAt = lastSyncAt,
            PersonaName = player?.PersonaName ?? string.Empty,
            AvatarUrl = player?.AvatarFull ?? string.Empty,
            ProfileUrl = player?.ProfileUrl ?? string.Empty,
            Visibility = player?.CommunityVisibilityState ?? 0
        };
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
