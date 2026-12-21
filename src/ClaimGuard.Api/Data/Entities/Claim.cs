namespace ClaimGuard.Api.Data.Entities;

public class Claim
{
    public Guid Id { get; set; }

    /// <summary>Human-readable identifier, e.g. CLM-20261217-A1B2C3. Unique.</summary>
    public required string ClaimNumber { get; set; }

    public Guid PolicyId { get; set; }

    public Policy? Policy { get; set; }

    public ClaimStatus Status { get; set; }

    public decimal AmountClaimed { get; set; }

    public DateOnly IncidentDate { get; set; }

    public required string Description { get; set; }

    public DateTimeOffset SubmittedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>
    /// Optimistic concurrency token mapped to PostgreSQL's xmin system column.
    /// Stops two adjusters from changing the same claim's status at the same time.
    /// </summary>
    public uint Version { get; set; }

    public List<ClaimNote> Notes { get; set; } = [];
}
