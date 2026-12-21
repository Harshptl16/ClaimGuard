namespace ClaimGuard.Api.Data.Entities;

/// <summary>
/// A sign-in account. Customers are linked to the policyholder whose policies and claims they own;
/// adjusters and admins are staff accounts with no policyholder.
/// </summary>
public class UserAccount
{
    public Guid Id { get; set; }

    /// <summary>Stored lower-case and trimmed so sign-in is case-insensitive. Unique.</summary>
    public required string Email { get; set; }

    /// <summary>PBKDF2 hash from ASP.NET Core's PasswordHasher. The password itself is never stored.</summary>
    public required string PasswordHash { get; set; }

    public UserRole Role { get; set; }

    /// <summary>Set for customers only: the policyholder this account acts for.</summary>
    public Guid? PolicyholderId { get; set; }

    public Policyholder? Policyholder { get; set; }

    /// <summary>Consecutive failed sign-ins since the last success or lockout.</summary>
    public int FailedLoginCount { get; set; }

    /// <summary>While in the future, every sign-in attempt is rejected.</summary>
    public DateTimeOffset? LockoutEndsAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
