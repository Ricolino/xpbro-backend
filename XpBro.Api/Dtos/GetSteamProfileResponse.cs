namespace XpBro.Api.Dtos;

public sealed record GetSteamProfileResponse
{
    public string SteamId { get; init; } = string.Empty;

    public bool Configured { get; init; }

    public bool Connected { get; init; }

    public int GamesCount { get; init; }

    public int ImportedGamesCount { get; init; }

    public DateTimeOffset? LastSyncAt { get; init; }

    public string PersonaName { get; init; } = string.Empty;

    public string AvatarUrl { get; init; } = string.Empty;

    public string ProfileUrl { get; init; } = string.Empty;

    public int Visibility { get; init; }
}
