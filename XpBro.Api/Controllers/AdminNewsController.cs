using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using XpBro.Api.News;
using XpBro.Api.Services;

namespace XpBro.Api.Controllers;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/admin/news")]
public sealed class AdminNewsController(INewsService news) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<NewsDetailsDto>> Create(CreateNewsRequest request, CancellationToken cancellationToken)
    {
        NewsDetailsDto result = await news.Create(request, cancellationToken);
        return Created($"/api/news/{result.Slug}", result);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<NewsDetailsDto>> Update(long id, UpdateNewsRequest request, CancellationToken cancellationToken)
    {
        NewsDetailsDto? result = await news.Update(id, request, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        return await news.Delete(id, cancellationToken) ? NoContent() : NotFound();
    }

    [HttpPost("{id:long}/publish")]
    public async Task<IActionResult> Publish(long id, CancellationToken cancellationToken)
    {
        return await news.Publish(id, cancellationToken) ? NoContent() : NotFound();
    }
}
