using XpBro.Models.Games;

namespace XpBro.RepoInterfaces;

public interface IGamesRepository
{
    Task Insert(Game game);

    Task<(int ImportedGamesCount, int TotalGamesCount)> SyncUserGames(
        Guid userId,
        Guid platformId,
        IReadOnlyCollection<Game> games);

    Task<(int TotalGamesCount, DateTimeOffset? LastSyncAt)> GetUserGamesStats(
        Guid userId,
        Guid platformId);

    Task<List<OwnedGame>> GetOwnedGames(Guid userId);

    Task<IReadOnlyDictionary<string, CollectionRanking>> GetCollectionRankings(Guid userId);
}
