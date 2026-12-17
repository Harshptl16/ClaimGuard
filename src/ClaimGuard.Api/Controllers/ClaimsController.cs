using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClaimGuard.Api.Controllers;

/// <summary>
/// Thin controller: routing and HTTP concerns only. Business rules live in <see cref="ClaimService"/>.
/// Sprint 2 adds role policies to each action (OWASP API5).
/// </summary>
[Route("api/v1/claims")]
public sealed class ClaimsController(ClaimService claims) : ApiControllerBase
{
    /// <summary>Files a new claim. The status is always set to Submitted by the server.</summary>
    [HttpPost]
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

    /// <summary>Returns one claim with its notes.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ClaimResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ClaimResponse>> Get(Guid id, CancellationToken ct)
    {
        var result = await claims.GetAsync(id, ct);
        return result.Succeeded ? result.Value! : Failure(result);
    }

    /// <summary>Adjuster queue: claims oldest first, optionally filtered by status. Page size is capped at 50.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResponse<ClaimQueueItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<ClaimQueueItem>>> GetQueue([FromQuery] ClaimQueueQuery query, CancellationToken ct) =>
        await claims.GetQueueAsync(query, ct);

    /// <summary>Moves a claim to its next status. Invalid transitions return 409.</summary>
    [HttpPatch("{id:guid}/status")]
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
