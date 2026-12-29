using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimGuard.Api.Controllers;

/// <summary>Shared mapping from service results to HTTP responses with ProblemDetails bodies.</summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    protected ActionResult Failure<T>(ServiceResult<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);

        switch (result.Error)
        {
            case ServiceError.NotFound:
                return Problem(statusCode: StatusCodes.Status404NotFound, title: result.Message);
            case ServiceError.Unauthorized:
                return Problem(statusCode: StatusCodes.Status401Unauthorized, title: result.Message);
            case ServiceError.Conflict:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: result.Message);
            case ServiceError.Invalid:
                ModelState.AddModelError(result.Field ?? string.Empty, result.Message ?? "Invalid value.");
                return ValidationProblem(ModelState);
            default:
                throw new InvalidOperationException("Failure() was called with a successful result.");
        }
    }
}
