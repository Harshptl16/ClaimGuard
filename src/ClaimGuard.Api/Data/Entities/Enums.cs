namespace ClaimGuard.Api.Data.Entities;

public enum ClaimStatus
{
    Submitted,
    InReview,
    Approved,
    Denied
}

public enum PolicyType
{
    Health,
    Dental,
    Travel,
    Disability
}

public enum UserRole
{
    Customer,
    Adjuster,
    Admin
}
