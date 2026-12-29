using ClaimGuard.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Data;

/// <summary>
/// Synthetic demo data for local development. Every name and email is fictional,
/// and emails use the reserved example.com domain.
/// </summary>
public static class SeedData
{
    public const int MinimumDemoPasswordLength = 12;

    public const string AdjusterEmail = "adjuster@example.com";
    public const string AdminEmail = "admin@example.com";

    /// <summary>
    /// Creates one customer account per seeded policyholder (same email), plus one adjuster and one admin.
    /// All share the demo password from configuration. Runs once: skipped if any account exists.
    /// </summary>
    public static async Task SeedUsersAsync(ClaimGuardDbContext db, IPasswordHasher<UserAccount> hasher, string demoPassword, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(hasher);
        ArgumentNullException.ThrowIfNull(time);

        if (await db.Users.AnyAsync())
        {
            return;
        }

        var now = time.GetUtcNow();
        var holders = await db.Policyholders.AsNoTracking().ToListAsync();

        var accounts = holders
            .Select(h => NewAccount(h.Email, UserRole.Customer, h.Id, now))
            .Append(NewAccount(AdjusterEmail, UserRole.Adjuster, null, now))
            .Append(NewAccount(AdminEmail, UserRole.Admin, null, now))
            .ToList();

        foreach (var account in accounts)
        {
            account.PasswordHash = hasher.HashPassword(account, demoPassword);
        }

        db.Users.AddRange(accounts);
        await db.SaveChangesAsync();
    }

    private static UserAccount NewAccount(string email, UserRole role, Guid? policyholderId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        Email = email,
        PasswordHash = string.Empty,
        Role = role,
        PolicyholderId = policyholderId,
        CreatedAt = now
    };

    public static async Task SeedAsync(ClaimGuardDbContext db, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(time);

        if (await db.Policyholders.AnyAsync())
        {
            return;
        }

        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var periodStart = today.AddMonths(-6);
        var periodEnd = today.AddMonths(6);

        var avery = Holder("Avery Sample", "avery.sample@example.com", now);
        var jordan = Holder("Jordan Placeholder", "jordan.placeholder@example.com", now);
        var priya = Holder("Priya Example", "priya.example@example.com", now);

        var averyHealth = NewPolicy("POL-100001", avery, PolicyType.Health, 5_000m, periodStart, periodEnd);
        var averyDental = NewPolicy("POL-100002", avery, PolicyType.Dental, 1_500m, periodStart, periodEnd);
        var jordanTravel = NewPolicy("POL-100003", jordan, PolicyType.Travel, 10_000m, periodStart, periodEnd);
        var priyaDisability = NewPolicy("POL-100004", priya, PolicyType.Disability, 25_000m, periodStart, periodEnd);

        var claims = new[]
        {
            NewClaim("CLM-SEED-000001", averyHealth, ClaimStatus.Submitted, 240.00m, today.AddDays(-12),
                "Physiotherapy sessions after a sprained ankle. Three visits, receipts attached.", now.AddDays(-10)),
            NewClaim("CLM-SEED-000002", averyDental, ClaimStatus.InReview, 380.50m, today.AddDays(-30),
                "Routine cleaning and one filling. Dentist invoice included.", now.AddDays(-28)),
            NewClaim("CLM-SEED-000003", jordanTravel, ClaimStatus.Approved, 1_250.00m, today.AddDays(-60),
                "Trip cancelled due to a flight cancellation by the airline. Non-refundable hotel booking.", now.AddDays(-55)),
            NewClaim("CLM-SEED-000004", jordanTravel, ClaimStatus.Denied, 90.00m, today.AddDays(-45),
                "Lost sunglasses at the airport.", now.AddDays(-44)),
            NewClaim("CLM-SEED-000005", priyaDisability, ClaimStatus.Submitted, 3_200.00m, today.AddDays(-5),
                "Short-term disability after a scheduled surgery. Doctor's note to follow.", now.AddDays(-4)),
            NewClaim("CLM-SEED-000006", averyHealth, ClaimStatus.InReview, 75.00m, today.AddDays(-8),
                "Prescription for antibiotics. Pharmacy receipt attached.", now.AddDays(-7)),
        };

        claims[1].Notes.Add(Note("adjuster", "Invoice matches the dental fee guide. Checking annual maximum.", now.AddDays(-20)));
        claims[2].Notes.Add(Note("adjuster", "Airline cancellation confirmed. Approved for the hotel amount only.", now.AddDays(-50)));
        claims[3].Notes.Add(Note("adjuster", "Personal items are not covered under this travel policy.", now.AddDays(-40)));
        claims[4].Notes.Add(Note("customer", "Doctor's note will be uploaded by Friday.", now.AddDays(-3)));

        db.Policyholders.AddRange(avery, jordan, priya);
        db.Claims.AddRange(claims);
        await db.SaveChangesAsync();
    }

    private static Policyholder Holder(string name, string email, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        FullName = name,
        Email = email,
        CreatedAt = now
    };

    private static Policy NewPolicy(string number, Policyholder holder, PolicyType type, decimal limit, DateOnly start, DateOnly end)
    {
        var policy = new Policy
        {
            Id = Guid.CreateVersion7(),
            PolicyNumber = number,
            PolicyholderId = holder.Id,
            Type = type,
            CoverageLimit = limit,
            StartDate = start,
            EndDate = end
        };
        holder.Policies.Add(policy);
        return policy;
    }

    private static Claim NewClaim(string number, Policy policy, ClaimStatus status, decimal amount, DateOnly incident,
        string description, DateTimeOffset submitted) => new()
    {
        Id = Guid.CreateVersion7(),
        ClaimNumber = number,
        PolicyId = policy.Id,
        Status = status,
        AmountClaimed = amount,
        IncidentDate = incident,
        Description = description,
        SubmittedAt = submitted,
        UpdatedAt = submitted
    };

    private static ClaimNote Note(string author, string text, DateTimeOffset at) => new()
    {
        Id = Guid.CreateVersion7(),
        Author = author,
        Text = text,
        CreatedAt = at
    };
}
