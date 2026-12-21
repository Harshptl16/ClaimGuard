using System.ComponentModel.DataAnnotations;
using ClaimGuard.Api.Data.Entities;

namespace ClaimGuard.Api.Dtos;

// Request DTOs list only the fields a caller may set. Anything else in the JSON body,
// such as "status" or "id", is ignored, which blocks mass assignment (OWASP API3).

public sealed class CreateClaimRequest
{
    [Required]
    public Guid? PolicyId { get; init; }

    [Required]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true)]
    public decimal? AmountClaimed { get; init; }

    [Required]
    public DateOnly? IncidentDate { get; init; }

    [Required]
    [StringLength(2000, MinimumLength = 10)]
    public string? Description { get; init; }
}

public sealed class UpdateClaimStatusRequest
{
    [Required]
    public ClaimStatus? Status { get; init; }

    /// <summary>Optional reason. When given, it is saved as a note on the claim.</summary>
    [StringLength(500)]
    public string? Reason { get; init; }
}

public sealed class CreateClaimNoteRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string? Text { get; init; }
}

public sealed class ClaimQueueQuery
{
    public ClaimStatus? Status { get; init; }

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = Services.Paging.DefaultPageSize;
}

// Response DTOs are explicit records: internal fields (concurrency version, policyholder
// details, audit data) can never leak by accident (OWASP API3).

public sealed record ClaimResponse(
    Guid Id,
    string ClaimNumber,
    Guid PolicyId,
    ClaimStatus Status,
    decimal AmountClaimed,
    DateOnly IncidentDate,
    string Description,
    DateTimeOffset SubmittedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<ClaimStatus> AllowedNextStatuses,
    IReadOnlyList<ClaimNoteResponse> Notes);

public sealed record ClaimQueueItem(
    Guid Id,
    string ClaimNumber,
    ClaimStatus Status,
    decimal AmountClaimed,
    DateTimeOffset SubmittedAt);

public sealed record ClaimNoteResponse(
    Guid Id,
    string Author,
    string Text,
    DateTimeOffset CreatedAt);
