using ClaimGuard.Api.Data;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Services;

/// <summary>
/// Password sign-in with account lockout (OWASP API2). Every failure returns the same generic
/// result, so a caller can't tell an unknown email from a wrong password or a locked account.
/// </summary>
public sealed class AuthService(
    ClaimGuardDbContext db,
    IPasswordHasher<UserAccount> hasher,
    JwtTokenService tokens,
    TimeProvider time)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    public const string GenericFailure = "Invalid email or password.";

    // Verifying against a real hash even when the email doesn't exist makes both failure paths
    // take about the same time, so response timing can't be used to discover valid emails.
    private static readonly UserAccount TimingDummy = new() { Email = "timing@invalid", PasswordHash = string.Empty };
    private static readonly string TimingDummyHash = new PasswordHasher<UserAccount>().HashPassword(TimingDummy, Guid.NewGuid().ToString());

    public async Task<ServiceResult<TokenResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = NormalizeEmail(request.Email!);
        var password = request.Password!;
        var now = time.GetUtcNow();

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);
        if (user is null)
        {
            hasher.VerifyHashedPassword(TimingDummy, TimingDummyHash, password);
            return Failure();
        }

        if (user.LockoutEndsAt is { } lockedUntil && lockedUntil > now)
        {
            hasher.VerifyHashedPassword(user, user.PasswordHash, password); // same timing as any other failure
            Audit(user, "LoginRejectedLocked", now);
            await db.SaveChangesAsync(ct);
            return Failure();
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= MaxFailedAttempts)
            {
                user.LockoutEndsAt = now.Add(LockoutDuration);
                user.FailedLoginCount = 0;
                Audit(user, "AccountLocked", now);
            }
            else
            {
                Audit(user, "LoginFailed", now);
            }

            await db.SaveChangesAsync(ct);
            return Failure();
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            // The hashing algorithm or iteration count has been upgraded since this hash was made.
            user.PasswordHash = hasher.HashPassword(user, password);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndsAt = null;
        Audit(user, "LoginSucceeded", now);
        await db.SaveChangesAsync(ct);

        return ServiceResult<TokenResponse>.Ok(tokens.CreateToken(user));
    }

    public static string NormalizeEmail(string email)
    {
        ArgumentNullException.ThrowIfNull(email);
        return email.Trim().ToLowerInvariant();
    }

    private static ServiceResult<TokenResponse> Failure() => ServiceResult<TokenResponse>.Unauthorized(GenericFailure);

    private void Audit(UserAccount user, string action, DateTimeOffset now) => db.AuditLog.Add(new AuditLogEntry
    {
        OccurredAt = now,
        Actor = $"{user.Role.ToString().ToLowerInvariant()}:{user.Id}",
        Action = action,
        EntityType = nameof(UserAccount),
        EntityId = user.Id
    });
}
