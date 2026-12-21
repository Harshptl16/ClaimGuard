using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClaimGuard.Api.Controllers;

/// <summary>
/// Thin controller: routing and authorization only. Business rules, including ownership checks,
/// live in <see cref="ClaimService"/>. Every action names its role policy explicitly (OWASP API5).
/// </summary>
[Route("api/v1/claims")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class ClaimsController(ClaimService claims) : ApiControllerBase
{
    /// <summary>Customers only: files a claim against one of their own policies. Status is always Submitted.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.Customer)]
    [ProducesResponseType<ClaimResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimResponse>> Create(CreateClaimRequest request, CancellationToken ct)
    {
        var result = await claims.CreateAsync(request, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value)
            : Failure(result);
    }

    /// <summary>Returns one claim with its notes. Customers see only their own claims; others return 404.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(Policy = Policies.CustomerOrAdjuster)]
    [ProducesResponseType<ClaimResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimResponse>> Get(Guid id, CancellationToken ct)
    {
        var result = await claims.GetAsync(id, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }

    /// <summary>Adjusters only. Queue: claims oldest first, optionally filtered by status. Page size is capped at 50.</summary>
    [HttpGet]
    [Authorize(Policy = Policies.Adjuster)]
    [ProducesResponseType<PagedResponse<ClaimQueueItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<ClaimQueueItem>>> GetQueue([FromQuery] ClaimQueueQuery query, CancellationToken ct) =>
        await claims.GetQueueAsync(query, ct);

    /// <summary>Adjusters only: moves a claim to its next status. Invalid transitions return 409.</summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Policy = Policies.Adjuster)]
    [ProducesResponseType<ClaimResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ClaimResponse>> UpdateStatus(Guid id, UpdateClaimStatusRequest request, CancellationToken ct)
    {
        var result = await claims.UpdateStatusAsync(id, request, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }

    /// <summary>Adds a plain-text note to a claim (max 2,000 characters).</summary>
    [HttpPost("{id:guid}/notes")]
    [Authorize(Policy = Policies.CustomerOrAdjuster)]
    [ProducesResponseType<ClaimNoteResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimNoteResponse>> AddNote(Guid id, CreateClaimNoteRequest request, CancellationToken ct)
    {
        var result = await claims.AddNoteAsync(id, request, ct);
        return result.Succeeded
            ? CreatedAtAction(nameof(Get), new { id }, result.Value)
            : Failure(result);
    }
}
