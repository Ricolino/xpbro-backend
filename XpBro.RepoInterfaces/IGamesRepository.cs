using XpBro.Models.Games;

namespace XpBro.RepoInterfaces;

public interface IGamesRepository
{
    Task Insert(Game game);

    Task<(int ImportedGamesCount, int TotalGamesCount)> SyncUserGames(
        Guid userId,
        Guid platformId,
        IReadOnlyCollection<Game> games);
}
