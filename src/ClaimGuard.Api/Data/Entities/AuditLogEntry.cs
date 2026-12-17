namespace ClaimGuard.Api.Data.Entities;

/// <summary>
/// Append-only record of who did what to which entity. Holds identifiers and actions only,
/// never claim descriptions or note text, so it can't leak personal data.
/// </summary>
public class AuditLogEntry
{
    public long Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public required string Actor { get; set; }

    /// <summary>E.g. ClaimCreated, ClaimStatusChanged, ClaimNoteAdded.</summary>
    public required string Action { get; set; }

    public required string EntityType { get; set; }

    public Guid EntityId { get; set; }

    /// <summary>Non-sensitive detail, e.g. "Submitted -> InReview".</summary>
    public string? Details { get; set; }
}
