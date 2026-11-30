namespace XpBro.Models.News;

public sealed class NewsPost
{
    public long Id { get; set; }

    public string Slug { get; set; } = "";

    public string Title { get; set; } = "";

    public string Excerpt { get; set; } = "";

    public string BodyHtml { get; set; } = "";

    public string? CoverImageUrl { get; set; }

    public NewsPostType Type { get; set; }

    public bool IsPinned { get; set; }

    public bool IsPublished { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
