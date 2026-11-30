using System.ComponentModel.DataAnnotations;
using XpBro.Models.News;

namespace XpBro.Api.News;

public class NewsListItemDto
{
    public long Id { get; init; }
    public string Slug { get; init; } = "";
    public string Title { get; init; } = "";
    public string Excerpt { get; init; } = "";
    public string? CoverImageUrl { get; init; }
    public NewsPostType Type { get; init; }
    public bool IsPinned { get; init; }
    public DateTimeOffset? PublishedAt { get; init; }
}

public sealed class NewsDetailsDto : NewsListItemDto
{
    public string BodyHtml { get; init; } = "";
    public bool IsPublished { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
}

public sealed class NewsPageDto
{
    public IReadOnlyList<NewsListItemDto> Items { get; init; } = [];
    public string? NextCursor { get; init; }
}

public sealed class UnreadCountDto
{
    public int Count { get; init; }
}

public class CreateNewsRequest
{
    [Required, MaxLength(200)]
    public string Slug { get; init; } = "";

    [Required, MaxLength(300)]
    public string Title { get; init; } = "";

    [Required, MaxLength(1000)]
    public string Excerpt { get; init; } = "";

    [Required]
    public string BodyHtml { get; init; } = "";

    [MaxLength(1000)]
    public string? CoverImageUrl { get; init; }

    [Required]
    public NewsPostType Type { get; init; }

    public bool IsPinned { get; init; }
}

public sealed class UpdateNewsRequest : CreateNewsRequest;
