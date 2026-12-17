using System.Globalization;
using ClaimGuard.Api.Data.Entities;

namespace ClaimGuard.IntegrationTests;

/// <summary>Creates isolated, synthetic test data. Every call makes new rows with unique identifiers.</summary>
public static class TestData
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>Creates a policyholder with one active policy (covers the last and next six months).</summary>
    public static Task<Policy> CreatePolicyAsync(ApiFactory factory, decimal coverageLimit = 5_000m)
    {
        ArgumentNullException.ThrowIfNull(factory);

        return factory.WithDbAsync(async db =>
        {
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var holder = new Policyholder
            {
                Id = Guid.CreateVersion7(),
                FullName = "Test Holder " + suffix,
                Email = $"holder-{suffix}@example.com",
                CreatedAt = DateTimeOffset.UtcNow
            };
            var policy = new Policy
            {
                Id = Guid.CreateVersion7(),
                PolicyNumber = "POL-T" + suffix.ToUpperInvariant(),
                PolicyholderId = holder.Id,
                Type = PolicyType.Health,
                CoverageLimit = coverageLimit,
                StartDate = Today.AddMonths(-6),
                EndDate = Today.AddMonths(6)
            };

            db.Policyholders.Add(holder);
            db.Policies.Add(policy);
            await db.SaveChangesAsync();
            return policy;
        });
    }

    public static object NewClaimBody(Guid policyId, decimal amount = 150m, DateOnly? incidentDate = null) => new
    {
        policyId,
        amountClaimed = amount,
        incidentDate = (incidentDate ?? Today.AddDays(-3)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        description = "Physiotherapy session after a sprained ankle."
    };
}
