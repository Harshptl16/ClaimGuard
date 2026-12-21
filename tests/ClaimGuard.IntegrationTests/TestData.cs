using System.Globalization;
using ClaimGuard.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;

namespace ClaimGuard.IntegrationTests;

/// <summary>A customer account with one active policy, and the plain-text password for signing in.</summary>
public sealed record TestCustomer(UserAccount User, Policy Policy, string Password);

/// <summary>A staff account (adjuster or admin) and its plain-text password.</summary>
public sealed record TestStaff(UserAccount User, string Password);

/// <summary>Creates isolated, synthetic test data. Every call makes new rows with unique identifiers.</summary>
public static class TestData
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>
    /// Passwords are generated per run rather than written in the source,
    /// so secret scanners have nothing to flag and nothing can be reused.
    /// </summary>
    public static string NewPassword() => "Pw-" + Guid.NewGuid().ToString("N");

    /// <summary>Creates a policyholder with one active policy (covering the last and next six months) and a customer account.</summary>
    public static Task<TestCustomer> CreateCustomerAsync(ApiFactory factory, decimal coverageLimit = 5_000m)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var hasher = factory.GetService<IPasswordHasher<UserAccount>>();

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
            var password = NewPassword();
            var user = NewUser(holder.Email, UserRole.Customer, holder.Id);
            user.PasswordHash = hasher.HashPassword(user, password);

            db.Policyholders.Add(holder);
            db.Policies.Add(policy);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return new TestCustomer(user, policy, password);
        });
    }

    public static Task<TestStaff> CreateStaffAsync(ApiFactory factory, UserRole role)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (role == UserRole.Customer)
        {
            throw new ArgumentException("Use CreateCustomerAsync for customers.", nameof(role));
        }

        var hasher = factory.GetService<IPasswordHasher<UserAccount>>();

        return factory.WithDbAsync(async db =>
        {
            var password = NewPassword();
            var user = NewUser($"{role.ToString().ToLowerInvariant()}-{Guid.NewGuid():N}@example.com", role, null);
            user.PasswordHash = hasher.HashPassword(user, password);

            db.Users.Add(user);
            await db.SaveChangesAsync();
            return new TestStaff(user, password);
        });
    }

    public static object NewClaimBody(Guid policyId, decimal amount = 150m, DateOnly? incidentDate = null) => new
    {
        policyId,
        amountClaimed = amount,
        incidentDate = (incidentDate ?? Today.AddDays(-3)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        description = "Physiotherapy session after a sprained ankle."
    };

    private static UserAccount NewUser(string email, UserRole role, Guid? policyholderId) => new()
    {
        Id = Guid.CreateVersion7(),
        Email = email,
        PasswordHash = string.Empty,
        Role = role,
        PolicyholderId = policyholderId,
        CreatedAt = DateTimeOffset.UtcNow
    };
}
