using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Security;

namespace ClaimGuard.Api.Services;

/// <summary>
/// Object-level authorization (OWASP API1: BOLA). Every service query that loads a policy or claim
/// for a caller goes through these filters, so the ownership rule lives in exactly one place.
/// Adjusters see everything; customers see only what belongs to their own policyholder.
/// Anything filtered out is reported as "not found", never "forbidden", so IDs can't be probed.
/// </summary>
public static class Ownership
{
    public static IQueryable<Policy> VisibleTo(this IQueryable<Policy> policies, ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return user.Role switch
        {
            UserRole.Adjuster => policies,
            UserRole.Customer when user.PolicyholderId is { } holderId => policies.Where(p => p.PolicyholderId == holderId),
            _ => policies.Where(_ => false) // anyone else (including admins) sees no policies
        };
    }

    public static IQueryable<Claim> VisibleTo(this IQueryable<Claim> claims, ICurrentUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        return user.Role switch
        {
            UserRole.Adjuster => claims,
            UserRole.Customer when user.PolicyholderId is { } holderId => claims.Where(c => c.Policy!.PolicyholderId == holderId),
            _ => claims.Where(_ => false)
        };
    }
}
