using ClaimGuard.Api.Data;
using ClaimGuard.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Services;

public sealed class PolicyService(ClaimGuardDbContext db, TimeProvider time)
{
    public async Task<ServiceResult<PolicyResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        // Sprint 2: owner or adjuster only (OWASP API1).
        var policy = await db.Policies.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (policy is null)
        {
            return ServiceResult<PolicyResponse>.NotFound("Policy not found.");
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        return ServiceResult<PolicyResponse>.Ok(policy.ToResponse(today));
    }
}
