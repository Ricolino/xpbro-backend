using System.Text.Json;
using Microsoft.Extensions.Options;
using XpBro.Api.Options;
using XpBro.Api.Services;
using XpBro.Models.News;
using XpBro.Models.Users;
using XpBro.RepoInterfaces;

namespace XpBro.Api.News;

public sealed class NewsService(
    INewsRepository news,
    IUserRepository users,
    ICurrentUserService currentUser,
    IOptions<NewsOptions> options) : INewsService
{
    public async Task<NewsPageDto> GetPublished(string? cursor, CancellationToken cancellationToken)
    {
        NewsCursor decoded = DecodeCursor(cursor);
        int pageSize = Math.Clamp(options.Value.PageSize, 1, 100);
        (IReadOnlyList<NewsPost> items, bool hasMore) = await news.GetPublished(decoded, pageSize, cancellationToken);
        NewsPost? last = items.LastOrDefault();

        return new NewsPageDto
        {
            Items = items.Select(post => post.ToListDto()).ToList(),
            NextCursor = hasMore && last is not null ? EncodeCursor(last) : null
        };
    }

    public async Task<NewsDetailsDto?> GetBySlug(string slug, CancellationToken cancellationToken)
    {
        NewsPost? post = await news.GetBySlug(slug, cancellationToken);
        return post?.ToDetailsDto();
    }

    public async Task<int> GetUnreadCount(CancellationToken cancellationToken)
    {
        User? user = await users.GetById(currentUser.UserId());
        if (user?.LastReadNewsId is not long lastReadId)
        {
            return 0;
        }

        return await news.CountPublishedAfter(lastReadId, cancellationToken);
    }

    public async Task MarkAllRead(CancellationToken cancellationToken)
    {
        long? latestId = await news.GetLatestPublishedId(cancellationToken);
        await users.SetLastReadNewsId(currentUser.UserId(), latestId);
    }

    public async Task<NewsDetailsDto> Create(CreateNewsRequest request, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        NewsPost post = new()
        {
            Slug = request.Slug.Trim(),
            Title = request.Title.Trim(),
            Excerpt = request.Excerpt.Trim(),
            BodyHtml = request.BodyHtml,
            CoverImageUrl = request.CoverImageUrl?.Trim(),
            Type = request.Type,
            IsPinned = request.IsPinned,
            CreatedAt = now,
            UpdatedAt = now
        };

        return (await news.Create(post, cancellationToken)).ToDetailsDto();
    }

    public async Task<NewsDetailsDto?> Update(long id, UpdateNewsRequest request, CancellationToken cancellationToken)
    {
        NewsPost? post = await news.GetById(id, cancellationToken);
        if (post is null)
        {
            return null;
        }

        post.Slug = request.Slug.Trim();
        post.Title = request.Title.Trim();
        post.Excerpt = request.Excerpt.Trim();
        post.BodyHtml = request.BodyHtml;
        post.CoverImageUrl = request.CoverImageUrl?.Trim();
        post.Type = request.Type;
        post.IsPinned = request.IsPinned;
        post.UpdatedAt = DateTimeOffset.UtcNow;
        await news.Update(post, cancellationToken);
        return post.ToDetailsDto();
    }

    public async Task<bool> Delete(long id, CancellationToken cancellationToken)
    {
        if (await news.GetById(id, cancellationToken) is null)
        {
            return false;
        }

        await news.Delete(id, cancellationToken);
        return true;
    }

    public async Task<bool> Publish(long id, CancellationToken cancellationToken)
    {
        if (await news.GetById(id, cancellationToken) is null)
        {
            return false;
        }

        await news.Publish(id, DateTimeOffset.UtcNow, cancellationToken);
        return true;
    }

    private static NewsCursor DecodeCursor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return new NewsCursor(DateTimeOffset.MaxValue, long.MaxValue);
        }

        try
        {
            string paddedValue = value.Replace('-', '+').Replace('_', '/');
            paddedValue = paddedValue.PadRight(paddedValue.Length + (4 - paddedValue.Length % 4) % 4, '=');
            byte[] bytes = Convert.FromBase64String(paddedValue);
            NewsCursor? cursor = JsonSerializer.Deserialize<NewsCursor>(bytes);
            return cursor ?? throw new FormatException();
        }
        catch (Exception exception) when (exception is FormatException or JsonException)
        {
            throw new ArgumentException("The news cursor is invalid.", nameof(value));
        }
    }

    private static string EncodeCursor(NewsPost post)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new NewsCursor(post.PublishedAt!.Value, post.Id));
        return Convert.ToBase64String(bytes).TrimEnd('=');
    }
}
