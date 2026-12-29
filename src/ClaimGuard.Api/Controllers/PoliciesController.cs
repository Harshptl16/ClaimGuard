using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimGuard.Api.Controllers;

[Route("api/v1/policies")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class PoliciesController(PolicyService policies) : ApiControllerBase
{
    /// <summary>Returns policy details, never the policyholder's personal data. Customers see only their own policies.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.CustomerOrAdjuster)]
    [ProducesResponseType<PolicyResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PolicyResponse>> Get(Guid id, CancellationToken ct)
    {
        var result = await policies.GetAsync(id, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }
}
