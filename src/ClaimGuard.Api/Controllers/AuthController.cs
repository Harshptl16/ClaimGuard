using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ClaimGuard.Api.Controllers;

[Route("api/v1/auth")]
public sealed class AuthController(AuthService auth) : ApiControllerBase
{
    /// <summary>
    /// Exchanges an email and password for a 15-minute access token. Every failure returns the same
    /// 401, and this endpoint has its own stricter rate limit against password guessing.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.AuthPolicy)]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<TokenResponse>> Token(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }
}
