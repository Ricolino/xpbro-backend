using XpBro.Models.News;

namespace XpBro.RepoInterfaces;

public interface INewsRepository
{
    Task<(IReadOnlyList<NewsPost> Items, bool HasMore)> GetPublished(
        NewsCursor cursor,
        int pageSize,
        CancellationToken cancellationToken);

    Task<NewsPost?> GetBySlug(string slug, CancellationToken cancellationToken);

    Task<NewsPost?> GetById(long id, CancellationToken cancellationToken);

    Task<NewsPost> Create(NewsPost post, CancellationToken cancellationToken);

    Task Update(NewsPost post, CancellationToken cancellationToken);

    Task Delete(long id, CancellationToken cancellationToken);

    Task Publish(long id, DateTimeOffset publishedAt, CancellationToken cancellationToken);

    Task<long?> GetLatestPublishedId(CancellationToken cancellationToken);

    Task<int> CountPublishedAfter(long lastReadNewsId, CancellationToken cancellationToken);
}

public sealed record NewsCursor(DateTimeOffset PublishedAt, long Id);
