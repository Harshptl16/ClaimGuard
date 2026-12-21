namespace ClaimGuard.Api.Data.Entities;

/// <summary>A customer who owns one or more policies. All data in this project is synthetic.</summary>
public class Policyholder
{
    public Guid Id { get; set; }

    public required string FullName { get; set; }

    public required string Email { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<Policy> Policies { get; set; } = [];
}
