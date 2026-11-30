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

    public async Task<List<OwnedGame>> GetOwnedGames(Guid userId)
    {
        List<OwnedGame> games = [];

        await using var connection = CreateConnection();

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
        """
        select
            p.slug,
            p.name,
            p.platform_type,
            g.external_game_id,
            g.name
        from xpbro.user_games ug
        inner join xpbro.games g on g.id = ug.game_id
        inner join xpbro.platforms p on p.id = g.platform_id
        where ug.user_id = @userId
        order by p.slug, g.external_game_id
        """;

        command.Parameters.AddWithValue("userId", userId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            games.Add(new OwnedGame
            {
                PlatformId = reader.GetString(0),
                PlatformName = reader.GetString(1),
                PlatformType = reader.GetString(2),
                GameId = reader.GetString(3),
                Name = reader.GetString(4)
            });
        }

        return games;
    }

    public async Task<IReadOnlyDictionary<string, CollectionRanking>> GetCollectionRankings(Guid userId)
    {
        Dictionary<string, CollectionRanking> rankings = new(StringComparer.Ordinal);

        await using var connection = CreateConnection();

        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText =
        """
        with user_counts as
        (
            select
                ug.user_id,
                count(*)::int as total_count,
                count(*) filter (where p.platform_type = 'board')::int as board_count,
                count(*) filter (where p.platform_type = 'digital')::int as digital_count
            from xpbro.user_games ug
            inner join xpbro.games g on g.id = ug.game_id
            inner join xpbro.platforms p on p.id = g.platform_id
            group by ug.user_id
        ), current_user_counts as
        (
            select
                coalesce(total_count, 0)::int as total_count,
                coalesce(board_count, 0)::int as board_count,
                coalesce(digital_count, 0)::int as digital_count
            from user_counts
            where user_id = @userId
        ), categories as
        (
            select 'total'::text as category, coalesce((select total_count from current_user_counts), 0)::int as collection_count
            union all
            select 'board', coalesce((select board_count from current_user_counts), 0)::int
            union all
            select 'digital', coalesce((select digital_count from current_user_counts), 0)::int
        )
        select
            c.category,
            case when c.collection_count = 0 then null else
                1 + (
                    select count(*)
                    from user_counts uc
                    where case c.category
                        when 'total' then uc.total_count
                        when 'board' then uc.board_count
                        else uc.digital_count
                    end > c.collection_count
                )::int
            end as rank,
            (
                select count(*)
                from user_counts uc
                where case c.category
                    when 'total' then uc.total_count
                    when 'board' then uc.board_count
                    else uc.digital_count
                end > 0
            )::int as participant_count
        from categories c
        """;

        command.Parameters.AddWithValue("userId", userId);

        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            rankings[reader.GetString(0)] = new CollectionRanking
            {
                Rank = reader.IsDBNull(1) ? null : reader.GetInt32(1),
                ParticipantCount = reader.GetInt32(2)
            };
        }

        return rankings;
    }
}
