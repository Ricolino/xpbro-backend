using Microsoft.Extensions.Configuration;
using Npgsql;
using XpBro.Models.News;
using XpBro.RepoInterfaces;

namespace XpBro.SupabaseRepo.News;

public sealed class NewsRepository(IConfiguration configuration) : INewsRepository
{
    private readonly string _connectionString = configuration.GetConnectionString("Db")!;

    private NpgsqlConnection CreateConnection() => new(_connectionString);

    public async Task<(IReadOnlyList<NewsPost> Items, bool HasMore)> GetPublished(NewsCursor cursor, int pageSize, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            select id, slug, title, excerpt, body_html, cover_image_url, type,
                   is_pinned, is_published, published_at, created_at, updated_at
            from xpbro.news_posts
            where is_published = true
              and published_at is not null
              and (published_at < @cursorPublishedAt
                   or (published_at = @cursorPublishedAt and id < @cursorId))
            order by published_at desc, id desc
            limit @limit
            """;
        command.Parameters.AddWithValue("cursorPublishedAt", cursor.PublishedAt);
        command.Parameters.AddWithValue("cursorId", cursor.Id);
        command.Parameters.AddWithValue("limit", pageSize + 1);

        List<NewsPost> items = [];
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(Map(reader));
        }

        bool hasMore = items.Count > pageSize;
        if (hasMore)
        {
            items.RemoveAt(items.Count - 1);
        }

        return (items, hasMore);
    }

    public async Task<NewsPost?> GetBySlug(string slug, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "select id, slug, title, excerpt, body_html, cover_image_url, type, is_pinned, is_published, published_at, created_at, updated_at from xpbro.news_posts where slug = @slug and is_published = true";
        command.Parameters.AddWithValue("slug", slug);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task<NewsPost?> GetById(long id, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "select id, slug, title, excerpt, body_html, cover_image_url, type, is_pinned, is_published, published_at, created_at, updated_at from xpbro.news_posts where id = @id";
        command.Parameters.AddWithValue("id", id);
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? Map(reader) : null;
    }

    public async Task<NewsPost> Create(NewsPost post, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            insert into xpbro.news_posts
                (slug, title, excerpt, body_html, cover_image_url, type, is_pinned, is_published, published_at, created_at, updated_at)
            values (@slug, @title, @excerpt, @bodyHtml, @coverImageUrl, @type, @isPinned, false, null, @createdAt, @updatedAt)
            returning id
            """;
        AddPostParameters(command, post);
        post.Id = (long)(await command.ExecuteScalarAsync(cancellationToken))!;
        return post;
    }

    public async Task Update(NewsPost post, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = """
            update xpbro.news_posts
            set slug = @slug, title = @title, excerpt = @excerpt, body_html = @bodyHtml,
                cover_image_url = @coverImageUrl, type = @type, is_pinned = @isPinned,
                updated_at = @updatedAt
            where id = @id
            """;
        AddPostParameters(command, post);
        command.Parameters.AddWithValue("id", post.Id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task Delete(long id, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "delete from xpbro.news_posts where id = @id";
        command.Parameters.AddWithValue("id", id);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task Publish(long id, DateTimeOffset publishedAt, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "update xpbro.news_posts set is_published = true, published_at = @publishedAt, updated_at = now() where id = @id";
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("publishedAt", publishedAt);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<long?> GetLatestPublishedId(CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "select id from xpbro.news_posts where is_published = true order by published_at desc, id desc limit 1";
        object? value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : (long)value;
    }

    public async Task<int> CountPublishedAfter(long lastReadNewsId, CancellationToken cancellationToken)
    {
        await using NpgsqlConnection connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using NpgsqlCommand command = connection.CreateCommand();
        command.CommandText = "select count(*) from xpbro.news_posts where is_published = true and id > @lastReadNewsId";
        command.Parameters.AddWithValue("lastReadNewsId", lastReadNewsId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static void AddPostParameters(NpgsqlCommand command, NewsPost post)
    {
        command.Parameters.AddWithValue("slug", post.Slug);
        command.Parameters.AddWithValue("title", post.Title);
        command.Parameters.AddWithValue("excerpt", post.Excerpt);
        command.Parameters.AddWithValue("bodyHtml", post.BodyHtml);
        command.Parameters.AddWithValue("coverImageUrl", (object?)post.CoverImageUrl ?? DBNull.Value);
        command.Parameters.AddWithValue("type", post.Type.ToString().ToLowerInvariant());
        command.Parameters.AddWithValue("isPinned", post.IsPinned);
        command.Parameters.AddWithValue("createdAt", post.CreatedAt);
        command.Parameters.AddWithValue("updatedAt", post.UpdatedAt);
    }

    private static NewsPost Map(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Slug = reader.GetString(1),
        Title = reader.GetString(2),
        Excerpt = reader.GetString(3),
        BodyHtml = reader.GetString(4),
        CoverImageUrl = reader.IsDBNull(5) ? null : reader.GetString(5),
        Type = Enum.Parse<NewsPostType>(reader.GetString(6), true),
        IsPinned = reader.GetBoolean(7),
        IsPublished = reader.GetBoolean(8),
        PublishedAt = reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9),
        CreatedAt = reader.GetFieldValue<DateTimeOffset>(10),
        UpdatedAt = reader.GetFieldValue<DateTimeOffset>(11)
    };
}
