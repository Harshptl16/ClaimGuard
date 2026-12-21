using ClaimGuard.Api.Data.Entities;

namespace ClaimGuard.Api.Dtos;

/// <summary>Policy details. Deliberately excludes the policyholder's name and email.</summary>
public sealed record PolicyResponse(
    Guid Id,
    string PolicyNumber,
    PolicyType Type,
    decimal CoverageLimit,
    DateOnly StartDate,
    DateOnly EndDate,
    bool IsActive);
