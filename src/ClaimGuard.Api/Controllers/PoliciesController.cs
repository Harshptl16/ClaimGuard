using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimGuard.Api.Controllers;

[Route("api/v1/policies")]
public sealed class PoliciesController(PolicyService policies) : ApiControllerBase
{
    /// <summary>Returns policy details. The policyholder's personal details are never included.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PolicyResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PolicyResponse>> Get(Guid id, CancellationToken ct)
    {
        var result = await policies.GetAsync(id, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }
}
