using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using XpBro.Api.Dtos;
using XpBro.Api.Services;
using XpBro.Models.Games;
using XpBro.RepoInterfaces;

namespace XpBro.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/games")]
public sealed class GamesController(
    ICurrentUserService currentUser,
    IGamesRepository games) : ControllerBase
{
    [HttpGet("collection")]
    public async Task<ActionResult<GamesCollectionResponse>> GetCollection()
    {
        Guid userId = currentUser.UserId();
        Task<List<OwnedGame>> ownedGamesTask = games.GetOwnedGames(userId);
        Task<IReadOnlyDictionary<string, CollectionRanking>> rankingsTask = games.GetCollectionRankings(userId);

        await Task.WhenAll(ownedGamesTask, rankingsTask);

        List<OwnedGame> ownedGames = await ownedGamesTask;
        IReadOnlyDictionary<string, CollectionRanking> rankings = await rankingsTask;

        GamesCollectionResponse response = new()
        {
            Platforms = [.. ownedGames
                .GroupBy(game => new { game.PlatformId, game.PlatformName, game.PlatformType })
                .OrderBy(platform => platform.Key.PlatformId)
                .Select(platform => new GamesCollectionPlatformResponse
                {
                    PlatformId = platform.Key.PlatformId,
                    PlatformName = platform.Key.PlatformName,
                    PlatformType = platform.Key.PlatformType,
                    Games = [.. platform
                        .DistinctBy(game => game.GameId)
                        .OrderBy(game => game.GameId)
                        .Select(game => new GamesCollectionGameResponse
                        {
                            Id = game.GameId,
                            Name = game.Name
                        })]
                })],
            Rankings = new GamesCollectionRankingsResponse
            {
                Total = ToRankingResponse(rankings, "total"),
                Board = ToRankingResponse(rankings, "board"),
                Digital = ToRankingResponse(rankings, "digital")
            }
        };

        return Ok(response);
    }

    private static GamesCollectionRankingResponse ToRankingResponse(
        IReadOnlyDictionary<string, CollectionRanking> rankings,
        string category)
    {
        if (!rankings.TryGetValue(category, out CollectionRanking? ranking))
        {
            return new GamesCollectionRankingResponse();
        }

        return new GamesCollectionRankingResponse
        {
            Rank = ranking.Rank,
            ParticipantCount = ranking.ParticipantCount
        };
    }
}
