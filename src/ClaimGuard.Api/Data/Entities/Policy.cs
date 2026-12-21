namespace ClaimGuard.Api.Data.Entities;

public class Policy
{
    public Guid Id { get; set; }

    /// <summary>Human-readable identifier, e.g. POL-100001. Unique.</summary>
    public required string PolicyNumber { get; set; }

    public Guid PolicyholderId { get; set; }

    public Policyholder? Policyholder { get; set; }

    public PolicyType Type { get; set; }

    /// <summary>Maximum amount a single claim can request.</summary>
    public decimal CoverageLimit { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public List<Claim> Claims { get; set; } = [];
}
