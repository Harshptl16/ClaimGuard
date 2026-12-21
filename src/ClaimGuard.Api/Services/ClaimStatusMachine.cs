using System.Collections.Frozen;
using ClaimGuard.Api.Data.Entities;

namespace ClaimGuard.Api.Services;

/// <summary>
/// The only legal claim lifecycle: Submitted → InReview → Approved or Denied.
/// Approved and Denied are final. Anything else is rejected with 409 Conflict.
/// </summary>
public static class ClaimStatusMachine
{
    private static readonly FrozenDictionary<ClaimStatus, ClaimStatus[]> Transitions =
        new Dictionary<ClaimStatus, ClaimStatus[]>
        {
            [ClaimStatus.Submitted] = [ClaimStatus.InReview],
            [ClaimStatus.InReview] = [ClaimStatus.Approved, ClaimStatus.Denied],
            [ClaimStatus.Approved] = [],
            [ClaimStatus.Denied] = []
        }.ToFrozenDictionary();

    public static bool CanTransition(ClaimStatus from, ClaimStatus to) =>
        Transitions.TryGetValue(from, out var next) && next.Contains(to);

    public static IReadOnlyList<ClaimStatus> AllowedNext(ClaimStatus from) =>
        Transitions.TryGetValue(from, out var next) ? Array.AsReadOnly(next) : [];

    public static bool IsFinal(ClaimStatus status) => AllowedNext(status).Count == 0;
}
