namespace XpBro.Api.Dtos;

public sealed class GamesCollectionResponse
{
    public List<GamesCollectionPlatformResponse> Platforms { get; init; } = [];

    public GamesCollectionRankingsResponse Rankings { get; init; } = new();
}

public sealed class GamesCollectionPlatformResponse
{
    public string PlatformId { get; init; } = string.Empty;

    public string PlatformName { get; init; } = string.Empty;

    public string PlatformType { get; init; } = string.Empty;

    public List<GamesCollectionGameResponse> Games { get; init; } = [];
}

public sealed class GamesCollectionGameResponse
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;
}

public sealed class GamesCollectionRankingsResponse
{
    public GamesCollectionRankingResponse Total { get; init; } = new();

    public GamesCollectionRankingResponse Board { get; init; } = new();

    public GamesCollectionRankingResponse Digital { get; init; } = new();
}

public sealed class GamesCollectionRankingResponse
{
    public int? Rank { get; init; }

    public int ParticipantCount { get; init; }
}
