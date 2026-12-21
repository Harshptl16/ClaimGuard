using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Services;

namespace ClaimGuard.Api.Dtos;

/// <summary>Entity-to-DTO mapping, written by hand so every exposed field is a deliberate choice.</summary>
public static class Mapping
{
    public static ClaimResponse ToResponse(this Claim claim)
    {
        ArgumentNullException.ThrowIfNull(claim);

        return new ClaimResponse(
            claim.Id,
            claim.ClaimNumber,
            claim.PolicyId,
            claim.Status,
            claim.AmountClaimed,
            claim.IncidentDate,
            claim.Description,
            claim.SubmittedAt,
            claim.UpdatedAt,
            ClaimStatusMachine.AllowedNext(claim.Status),
            [.. claim.Notes.OrderBy(n => n.CreatedAt).Select(n => n.ToResponse())]);
    }

    public static ClaimNoteResponse ToResponse(this ClaimNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return new ClaimNoteResponse(note.Id, note.Author, note.Text, note.CreatedAt);
    }

    public static PolicyResponse ToResponse(this Policy policy, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(policy);

        return new PolicyResponse(
            policy.Id,
            policy.PolicyNumber,
            policy.Type,
            policy.CoverageLimit,
            policy.StartDate,
            policy.EndDate,
            today >= policy.StartDate && today <= policy.EndDate);
    }
}
