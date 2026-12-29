using ClaimGuard.Api.Data;
using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Services;

public sealed class PolicyService(ClaimGuardDbContext db, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<ServiceResult<PolicyResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        // OWASP API1: owner or adjuster only. Someone else's policy returns NotFound.
        var policy = await db.Policies.AsNoTracking().VisibleTo(currentUser).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy is null)
        {
            return ServiceResult<PolicyResponse>.NotFound("Policy not found.");
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        return ServiceResult<PolicyResponse>.Ok(policy.ToResponse(today));
    }
}
