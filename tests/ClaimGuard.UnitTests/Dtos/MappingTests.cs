using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;

namespace ClaimGuard.UnitTests.Dtos;

public class MappingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Claim_response_never_exposes_internal_or_personal_fields()
    {
        // OWASP API3: these exist on the entities but must never appear in a response.
        string[] forbidden = ["Version", "Policy", "Policyholder", "FullName", "Email"];

        var exposed = typeof(ClaimResponse).GetProperties().Select(p => p.Name).ToList();

        foreach (var name in forbidden)
        {
            Assert.DoesNotContain(name, exposed);
        }
    }

    [Fact]
    public void Policy_response_never_exposes_the_policyholder()
    {
        var exposed = typeof(PolicyResponse).GetProperties().Select(p => p.Name).ToList();

        Assert.DoesNotContain("Policyholder", exposed);
        Assert.DoesNotContain("PolicyholderId", exposed);
        Assert.DoesNotContain("FullName", exposed);
        Assert.DoesNotContain("Email", exposed);
    }

    [Fact]
    public void Claim_response_lists_notes_oldest_first_and_the_allowed_next_statuses()
    {
        var claim = new Claim
        {
            Id = Guid.NewGuid(),
            ClaimNumber = "CLM-20261217-ABC123",
            Description = "Dental cleaning and filling.",
            Status = ClaimStatus.InReview,
            Notes =
            [
                new ClaimNote { Id = Guid.NewGuid(), Author = "adjuster", Text = "second", CreatedAt = Now },
                new ClaimNote { Id = Guid.NewGuid(), Author = "customer", Text = "first", CreatedAt = Now.AddHours(-1) }
            ]
        };

        var response = claim.ToResponse();

        Assert.Equal(new[] { "first", "second" }, response.Notes.Select(n => n.Text));
        Assert.Equal(new[] { ClaimStatus.Approved, ClaimStatus.Denied }, response.AllowedNextStatuses);
    }

    [Theory]
    [InlineData("2026-12-17", true)]    // inside the period
    [InlineData("2026-01-01", true)]    // first day counts
    [InlineData("2026-12-31", true)]    // last day counts
    [InlineData("2027-01-01", false)]   // expired
    [InlineData("2025-12-31", false)]   // not started
    public void Policy_is_active_only_within_its_period(string today, bool expected)
    {
        var policy = new Policy
        {
            Id = Guid.NewGuid(),
            PolicyNumber = "POL-100001",
            StartDate = new DateOnly(2026, 1, 1),
            EndDate = new DateOnly(2026, 12, 31)
        };

        var response = policy.ToResponse(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(expected, response.IsActive);
    }
}
