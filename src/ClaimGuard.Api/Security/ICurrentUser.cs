using System.Security.Claims;
using ClaimGuard.Api.Data.Entities;

namespace ClaimGuard.Api.Security;

/// <summary>
/// Who is making the current request, read from the validated JWT. Services ask this instead of
/// reading HttpContext directly, which keeps ownership rules testable and in one place.
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    UserRole? Role { get; }

    /// <summary>For customers: the policyholder whose policies and claims they may see.</summary>
    Guid? PolicyholderId { get; }

    bool IsAuthenticated { get; }

    bool IsAdjuster => Role == UserRole.Adjuster;

    /// <summary>Audit-log identity, e.g. "adjuster:0193…". An identifier, never an email or name.</summary>
    string AuditName => UserId is { } id && Role is { } role
        ? $"{role.ToString().ToLowerInvariant()}:{id}"
        : "anonymous";

    /// <summary>Shown as a note's author: the role only, so customers never see staff identities.</summary>
    string DisplayRole => Role?.ToString().ToLowerInvariant() ?? "anonymous";
}

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(ClaimNames.Subject), out var id) ? id : null;

    public UserRole? Role => Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimNames.Role), out var role) ? role : null;

    public Guid? PolicyholderId =>
        Guid.TryParse(Principal?.FindFirstValue(ClaimNames.PolicyholderId), out var id) ? id : null;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
}
