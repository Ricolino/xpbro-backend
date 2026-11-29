using Microsoft.Extensions.Configuration;
using Npgsql;
using XpBro.Models.Games;
using XpBro.RepoInterfaces;

namespace XpBro.SupabaseRepo.Games;

public sealed class GamesRepository(IConfiguration configuration) : IGamesRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("Db")!;

    private NpgsqlConnection CreateConnection()
    {
        return new NpgsqlConnection(_connectionString);
    }

    public async Task Insert(Game game)
    {
        await using var connection = CreateConnection();

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();

        command.CommandText =
        """
        INSERT INTO xpbro.games
        (
            id,
            platform_id,
            external_game_id,
            name,
            image_url,
            metadata
        )
        VALUES
        (
            @id,
            @platformId,
            @externalGameId,
            @name,
            @imageUrl,
            @metadata
        )
        """;

        command.Parameters.AddWithValue("id", game.Id);
        command.Parameters.AddWithValue("platformId", game.PlatformId);
        command.Parameters.AddWithValue("externalGameId", game.ExternalGameId);
        command.Parameters.AddWithValue("name", game.Name);
        command.Parameters.AddWithValue("imageUrl", (object?)game.ImageUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("metadata", NpgsqlTypes.NpgsqlDbType.Jsonb, game.Metadata);

        await command.ExecuteNonQueryAsync();

        throw new NotImplementedException();
    }

    public async Task<(int ImportedGamesCount, int TotalGamesCount)> SyncUserGames(
        Guid userId,
        Guid platformId,
        IReadOnlyCollection<Game> games)
    {
        await using var connection = CreateConnection();

        await connection.OpenAsync();

        await using NpgsqlTransaction transaction = await connection.BeginTransactionAsync();

        int importedGamesCount = 0;

        foreach (Game game in games)
        {
            await using var gameCommand = connection.CreateCommand();
            gameCommand.Transaction = transaction;
            gameCommand.CommandText =
            """
            insert into xpbro.games
            (
                id,
                platform_id,
                external_game_id,
                name,
                image_url,
                metadata
            )
            values
            (
                @id,
                @platformId,
                @externalGameId,
                @name,
                @imageUrl,
                @metadata
            )
            on conflict (platform_id, external_game_id)
            do update set
                name = excluded.name,
                image_url = excluded.image_url,
                metadata = excluded.metadata,
                updated_at = now()
            returning id
            """;

            gameCommand.Parameters.AddWithValue("id", game.Id);
            gameCommand.Parameters.AddWithValue("platformId", platformId);
            gameCommand.Parameters.AddWithValue("externalGameId", game.ExternalGameId);
            gameCommand.Parameters.AddWithValue("name", game.Name);
            gameCommand.Parameters.AddWithValue("imageUrl", (object?)game.ImageUrl ?? DBNull.Value);
            gameCommand.Parameters.AddWithValue("metadata", NpgsqlTypes.NpgsqlDbType.Jsonb, game.Metadata);

            Guid gameId = (Guid)(await gameCommand.ExecuteScalarAsync())!;

            await using var userGameCommand = connection.CreateCommand();
            userGameCommand.Transaction = transaction;
            userGameCommand.CommandText =
            """
            insert into xpbro.user_games
            (
                user_id,
                game_id,
                playtime_minutes
            )
            values
            (
                @userId,
                @gameId,
                @playtimeMinutes
            )
            on conflict (user_id, game_id)
            do update set
                playtime_minutes = excluded.playtime_minutes,
                updated_at = now()
            returning (xmax = 0)
            """;

            userGameCommand.Parameters.AddWithValue("userId", userId);
            userGameCommand.Parameters.AddWithValue("gameId", gameId);
            userGameCommand.Parameters.AddWithValue("playtimeMinutes", game.PlaytimeMinutes);

            bool inserted = (bool)(await userGameCommand.ExecuteScalarAsync())!;

            if (inserted)
            {
                importedGamesCount++;
            }
        }

        await using var countCommand = connection.CreateCommand();
        countCommand.Transaction = transaction;
        countCommand.CommandText =
        """
        select count(*)
        from xpbro.user_games ug
        inner join xpbro.games g on g.id = ug.game_id
        where ug.user_id = @userId
          and g.platform_id = @platformId
        """;

        countCommand.Parameters.AddWithValue("userId", userId);
        countCommand.Parameters.AddWithValue("platformId", platformId);

        int totalGamesCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync());

        await transaction.CommitAsync();

        return (importedGamesCount, totalGamesCount);
    }

    public async Task<(int TotalGamesCount, DateTimeOffset? LastSyncAt)> GetUserGamesStats(
        Guid userId,
        Guid platformId)
    {
        await using var connection = CreateConnection();

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
        """
        select
            count(*),
            max(ug.updated_at)
        from xpbro.user_games ug
        inner join xpbro.games g on g.id = ug.game_id
        where ug.user_id = @userId
          and g.platform_id = @platformId
        """;

        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.AddWithValue("platformId", platformId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
        {
            return (0, null);
        }

        int totalGamesCount = Convert.ToInt32(reader.GetInt64(0));
        DateTimeOffset? lastSyncAt = reader.IsDBNull(1)
            ? null
            : reader.GetFieldValue<DateTimeOffset>(1);

        return (totalGamesCount, lastSyncAt);
    }
}
