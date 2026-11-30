using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using XpBro.Api.Dtos;
using XpBro.Api.Services;
using XpBro.Models.Users;
using XpBro.RepoInterfaces;

namespace XpBro.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/xbox")]
public sealed class XboxController(
    IUserRepository users,
    ICurrentUserService currentUser,
    IPlatformsRepository platforms,
    IXboxOAuthService xboxOAuth,
    IConfiguration configuration,
    ILogger<XboxController> logger) : ControllerBase
{
    private const string NonceCookieName = ".XpBro.XboxConnectNonce";

    [HttpGet("profile")]
    public async Task<ActionResult<GetXboxProfileResponse>> GetProfile()
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user is null)
        {
            return NotFound();
        }

        Guid xboxPlatformId = await platforms.GetPlatformIdBySlug("xbox");
        string gamertag = await platforms.GetExternalUserName(userId, xboxPlatformId);
        string xuid = await platforms.GetExternalUserId(userId, xboxPlatformId);

        return Ok(new GetXboxProfileResponse
        {
            Gamertag = gamertag,
            Configured = !string.IsNullOrWhiteSpace(gamertag),
            Connected = !string.IsNullOrWhiteSpace(xuid)
        });
    }

    [HttpPost("connect")]
    public async Task<ActionResult<ConnectXboxResponse>> Connect()
    {
        Guid userId = currentUser.UserId();

        User? user = await users.GetById(userId);

        if (user is null)
        {
            return NotFound();
        }

        if (!user.IsActive)
        {
            return Forbid();
        }

        if (!xboxOAuth.IsConfigured)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                "Xbox account connection is not configured.");
        }

        XboxAuthorizationRequest authorization = xboxOAuth.CreateAuthorizationRequest(userId);

        Response.Cookies.Append(
            NonceCookieName,
            authorization.Nonce,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                MaxAge = TimeSpan.FromMinutes(10),
                Path = "/api/xbox/callback"
            });
        Response.Headers.CacheControl = "no-store";

        return Ok(new ConnectXboxResponse
        {
            AuthorizationUrl = authorization.Url
        });
    }

    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> Callback(
        [FromQuery] string? code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken)
    {
        string nonce = Request.Cookies[NonceCookieName] ?? string.Empty;
        Response.Cookies.Delete(
            NonceCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.None,
                Path = "/api/xbox/callback"
            });

        if (string.IsNullOrWhiteSpace(state))
        {
            return RedirectToProfile("error");
        }

        XboxAuthorizationState authorizationState;

        try
        {
            authorizationState = xboxOAuth.ValidateState(state, nonce);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "Xbox account connection returned invalid state.");
            return RedirectToProfile("error");
        }

        if (!string.IsNullOrWhiteSpace(error))
        {
            return RedirectToProfile("cancelled");
        }

        if (string.IsNullOrWhiteSpace(code))
        {
            return RedirectToProfile("error");
        }

        try
        {
            XboxProfileIdentity xboxProfile = await xboxOAuth.CompleteAuthorization(
                code,
                authorizationState.CodeVerifier,
                cancellationToken);

            User? user = await users.GetById(authorizationState.UserId);

            if (user is null || !user.IsActive)
            {
                return RedirectToProfile("error");
            }

            Guid xboxPlatformId = await platforms.GetPlatformIdBySlug("xbox");

            try
            {
                await platforms.SaveExternalAccount(
                    user.Id,
                    xboxPlatformId,
                    xboxProfile.Xuid,
                    xboxProfile.Gamertag);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                logger.LogWarning(
                    exception,
                    "Xbox account is already linked to another XPBRO account.");
                return RedirectToProfile("already-linked");
            }

            return RedirectToProfile("connected");
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "Xbox account authorization request failed.");
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "Xbox account authorization request timed out.");
        }
        catch (System.Text.Json.JsonException exception)
        {
            logger.LogWarning(exception, "Xbox account authorization returned invalid data.");
        }

        return RedirectToProfile("error");
    }

    private IActionResult RedirectToProfile(string status)
    {
        string? frontendUrl = configuration["Frontend:Url"];

        if (!Uri.TryCreate(frontendUrl, UriKind.Absolute, out Uri? frontendUri))
        {
            logger.LogError("Frontend:Url is missing or invalid for the Xbox callback.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        bool isSecureOrigin = frontendUri.Scheme == Uri.UriSchemeHttps;
        bool isLocalDevelopmentOrigin =
            frontendUri.Scheme == Uri.UriSchemeHttp &&
            frontendUri.Host == "localhost";

        if (!isSecureOrigin && !isLocalDevelopmentOrigin)
        {
            logger.LogError("Frontend:Url is missing or invalid for the Xbox callback.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        Uri profileUri = new(
            frontendUri,
            $"profile?xbox={Uri.EscapeDataString(status)}");

        return Redirect(profileUri.ToString());
    }
}
