using XpBro.Api.News;

namespace XpBro.Api.Services;

public interface INewsService
{
    Task<NewsPageDto> GetPublished(string? cursor, CancellationToken cancellationToken);
    Task<NewsDetailsDto?> GetBySlug(string slug, CancellationToken cancellationToken);
    Task<int> GetUnreadCount(CancellationToken cancellationToken);
    Task MarkAllRead(CancellationToken cancellationToken);
    Task<NewsDetailsDto> Create(CreateNewsRequest request, CancellationToken cancellationToken);
    Task<NewsDetailsDto?> Update(long id, UpdateNewsRequest request, CancellationToken cancellationToken);
    Task<bool> Delete(long id, CancellationToken cancellationToken);
    Task<bool> Publish(long id, CancellationToken cancellationToken);
}
