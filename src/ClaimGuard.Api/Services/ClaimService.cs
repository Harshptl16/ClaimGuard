using ClaimGuard.Api.Data;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using ClaimGuard.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.Api.Services;

public sealed class ClaimService(ClaimGuardDbContext db, ICurrentUser currentUser, TimeProvider time)
{
    public async Task<ServiceResult<ClaimResponse>> CreateAsync(CreateClaimRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        // [Required] on the DTO guarantees these are set by the time the controller calls us.
        var policyId = request.PolicyId!.Value;
        var amount = request.AmountClaimed!.Value;
        var incidentDate = request.IncidentDate!.Value;

        // OWASP API1: a customer can only file against their own policy. Someone else's policy
        // is reported as "not found", exactly like a policy that doesn't exist.
        var policy = await db.Policies.AsNoTracking().VisibleTo(currentUser).FirstOrDefaultAsync(p => p.Id == policyId, ct);
        if (policy is null)
        {
            return ServiceResult<ClaimResponse>.NotFound("Policy not found.");
        }

        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        if (incidentDate > today)
        {
            return ServiceResult<ClaimResponse>.Invalid(nameof(request.IncidentDate), "The incident date can't be in the future.");
        }

        if (incidentDate < policy.StartDate || incidentDate > policy.EndDate)
        {
            return ServiceResult<ClaimResponse>.Invalid(nameof(request.IncidentDate), "The incident date must fall within the policy period.");
        }

        if (amount > policy.CoverageLimit)
        {
            return ServiceResult<ClaimResponse>.Invalid(nameof(request.AmountClaimed), "The amount claimed exceeds the policy's coverage limit.");
        }

        var claim = new Claim
        {
            Id = Guid.CreateVersion7(),
            ClaimNumber = ClaimNumberGenerator.Next(now),
            PolicyId = policy.Id,
            Status = ClaimStatus.Submitted, // always server-set, never taken from the request
            AmountClaimed = amount,
            IncidentDate = incidentDate,
            Description = request.Description!.Trim(),
            SubmittedAt = now,
            UpdatedAt = now
        };

        db.Claims.Add(claim);
        db.AuditLog.Add(Audit("ClaimCreated", claim.Id, now));
        await db.SaveChangesAsync(ct);

        return ServiceResult<ClaimResponse>.Ok(claim.ToResponse());
    }

    public async Task<ServiceResult<ClaimResponse>> GetAsync(Guid id, CancellationToken ct)
    {
        // OWASP API1: owner or adjuster only. Another customer's claim returns NotFound.
        var claim = await db.Claims
            .AsNoTracking()
            .VisibleTo(currentUser)
            .Include(c => c.Notes)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        return claim is null
            ? ServiceResult<ClaimResponse>.NotFound("Claim not found.")
            : ServiceResult<ClaimResponse>.Ok(claim.ToResponse());
    }

    public async Task<PagedResponse<ClaimQueueItem>> GetQueueAsync(ClaimQueueQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (page, pageSize) = Paging.Normalize(query.Page, query.PageSize);

        // The queue is adjuster-only (enforced by the controller's policy). The ownership filter
        // still applies, as defence in depth if that policy is ever loosened by mistake.
        var claims = db.Claims.AsNoTracking().VisibleTo(currentUser);
        if (query.Status is { } status)
        {
            claims = claims.Where(c => c.Status == status);
        }

        var total = await claims.CountAsync(ct);
        var items = await claims
            .OrderBy(c => c.SubmittedAt)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ClaimQueueItem(c.Id, c.ClaimNumber, c.Status, c.AmountClaimed, c.SubmittedAt))
            .ToListAsync(ct);

        return new PagedResponse<ClaimQueueItem>(items, page, pageSize, total);
    }

    public async Task<ServiceResult<ClaimResponse>> UpdateStatusAsync(Guid id, UpdateClaimStatusRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var claim = await db.Claims.VisibleTo(currentUser).Include(c => c.Notes).FirstOrDefaultAsync(c => c.Id == id, ct);
        if (claim is null)
        {
            return ServiceResult<ClaimResponse>.NotFound("Claim not found.");
        }

        var from = claim.Status;
        var to = request.Status!.Value;
        if (!ClaimStatusMachine.CanTransition(from, to))
        {
            return ServiceResult<ClaimResponse>.Conflict($"A claim can't move from {from} to {to}.");
        }

        var now = time.GetUtcNow();
        claim.Status = to;
        claim.UpdatedAt = now;

        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            // Add through the DbSet, not claim.Notes: a new entity with a preset GUID key that EF only
            // finds through a navigation is treated as an existing row and would be UPDATEd, not INSERTed.
            // EF's relationship fixup still adds it to claim.Notes for the response.
            db.ClaimNotes.Add(NewNote(claim.Id, request.Reason.Trim(), now));
        }

        db.AuditLog.Add(Audit("ClaimStatusChanged", claim.Id, now, $"{from} -> {to}"));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed this claim between our read and our write.
            return ServiceResult<ClaimResponse>.Conflict("The claim was changed by someone else. Reload it and try again.");
        }

        return ServiceResult<ClaimResponse>.Ok(claim.ToResponse());
    }

    public async Task<ServiceResult<ClaimNoteResponse>> AddNoteAsync(Guid claimId, CreateClaimNoteRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        // OWASP API1: owner or adjuster only.
        if (!await db.Claims.VisibleTo(currentUser).AnyAsync(c => c.Id == claimId, ct))
        {
            return ServiceResult<ClaimNoteResponse>.NotFound("Claim not found.");
        }

        var now = time.GetUtcNow();
        var note = NewNote(claimId, request.Text!.Trim(), now);

        db.ClaimNotes.Add(note);
        db.AuditLog.Add(Audit("ClaimNoteAdded", claimId, now));
        await db.SaveChangesAsync(ct);

        return ServiceResult<ClaimNoteResponse>.Ok(note.ToResponse());
    }

    private ClaimNote NewNote(Guid claimId, string text, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        ClaimId = claimId,
        Author = currentUser.DisplayRole,
        Text = text,
        CreatedAt = now
    };

    private AuditLogEntry Audit(string action, Guid claimId, DateTimeOffset now, string? details = null) => new()
    {
        OccurredAt = now,
        Actor = currentUser.AuditName,
        Action = action,
        EntityType = nameof(Claim),
        EntityId = claimId,
        Details = details
    };
}
