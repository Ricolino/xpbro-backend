namespace XpBro.Api.Dtos;

public sealed record SyncSteamLibraryResponse
{
    public int GamesCount { get; init; }

    public int ImportedGamesCount { get; init; }

    public DateTimeOffset LastSyncAt { get; init; }
}
