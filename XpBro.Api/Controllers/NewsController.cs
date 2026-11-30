using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using XpBro.Api.News;
using XpBro.Api.Services;

namespace XpBro.Api.Controllers;

[ApiController]
[Route("api/news")]
public sealed class NewsController(INewsService news) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<NewsPageDto>> Get([FromQuery] string? cursor, CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await news.GetPublished(cursor, cancellationToken));
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new { error = exception.Message });
        }
    }

    [HttpGet("{slug}")]
    public async Task<ActionResult<NewsDetailsDto>> GetBySlug(string slug, CancellationToken cancellationToken)
    {
        NewsDetailsDto? result = await news.GetBySlug(slug, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [Authorize]
    [HttpGet("unread-count")]
    public async Task<ActionResult<UnreadCountDto>> GetUnreadCount(CancellationToken cancellationToken)
    {
        return Ok(new UnreadCountDto { Count = await news.GetUnreadCount(cancellationToken) });
    }

    [Authorize]
    [HttpPost("mark-all-read")]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await news.MarkAllRead(cancellationToken);
        return NoContent();
    }
}
