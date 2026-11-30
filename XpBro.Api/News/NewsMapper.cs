using XpBro.Models.News;

namespace XpBro.Api.News;

public static class NewsMapper
{
    public static NewsListItemDto ToListDto(this NewsPost post) => new()
    {
        Id = post.Id,
        Slug = post.Slug,
        Title = post.Title,
        Excerpt = post.Excerpt,
        CoverImageUrl = post.CoverImageUrl,
        Type = post.Type,
        IsPinned = post.IsPinned,
        PublishedAt = post.PublishedAt
    };

    public static NewsDetailsDto ToDetailsDto(this NewsPost post) => new()
    {
        Id = post.Id,
        Slug = post.Slug,
        Title = post.Title,
        Excerpt = post.Excerpt,
        BodyHtml = post.BodyHtml,
        CoverImageUrl = post.CoverImageUrl,
        Type = post.Type,
        IsPinned = post.IsPinned,
        IsPublished = post.IsPublished,
        PublishedAt = post.PublishedAt,
        CreatedAt = post.CreatedAt,
        UpdatedAt = post.UpdatedAt
    };
}
