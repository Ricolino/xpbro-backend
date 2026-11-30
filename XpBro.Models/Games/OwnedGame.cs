namespace XpBro.Models.Games;

public sealed class OwnedGame
{
    public string PlatformId { get; init; } = string.Empty;

    public string PlatformName { get; init; } = string.Empty;

    public string PlatformType { get; init; } = string.Empty;

    public string GameId { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

public sealed class CollectionRanking
{
    public int? Rank { get; init; }

    public int ParticipantCount { get; init; }
}
