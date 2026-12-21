using System.ComponentModel.DataAnnotations;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;

namespace ClaimGuard.UnitTests.Dtos;

/// <summary>
/// Checks the data-annotation rules that [ApiController] enforces before any controller code runs.
/// Each failure becomes a 400 ValidationProblemDetails response.
/// </summary>
public class RequestValidationTests
{
    private static CreateClaimRequest ValidClaim() => new()
    {
        PolicyId = Guid.NewGuid(),
        AmountClaimed = 120.50m,
        IncidentDate = new DateOnly(2026, 12, 1),
        Description = "Physiotherapy visit after a sprained ankle."
    };

    [Fact]
    public void A_complete_claim_request_is_valid()
    {
        Assert.Empty(Validate(ValidClaim()));
    }

    [Fact]
    public void A_claim_request_with_no_fields_reports_every_required_field()
    {
        var errors = Validate(new CreateClaimRequest());

        Assert.Contains(nameof(CreateClaimRequest.PolicyId), errors);
        Assert.Contains(nameof(CreateClaimRequest.AmountClaimed), errors);
        Assert.Contains(nameof(CreateClaimRequest.IncidentDate), errors);
        Assert.Contains(nameof(CreateClaimRequest.Description), errors);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-50")]
    [InlineData("1000000.01")]
    public void Rejects_amounts_outside_the_allowed_range(string amount)
    {
        var request = new CreateClaimRequest
        {
            PolicyId = Guid.NewGuid(),
            AmountClaimed = decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture),
            IncidentDate = new DateOnly(2026, 12, 1),
            Description = "Physiotherapy visit after a sprained ankle."
        };

        Assert.Contains(nameof(CreateClaimRequest.AmountClaimed), Validate(request));
    }

    [Theory]
    [InlineData(9)]      // too short to be useful
    [InlineData(2001)]   // over the limit (OWASP API4)
    public void Rejects_descriptions_outside_10_to_2000_characters(int length)
    {
        var request = new CreateClaimRequest
        {
            PolicyId = Guid.NewGuid(),
            AmountClaimed = 10m,
            IncidentDate = new DateOnly(2026, 12, 1),
            Description = new string('a', length)
        };

        Assert.Contains(nameof(CreateClaimRequest.Description), Validate(request));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2000, true)]
    [InlineData(2001, false)]
    public void Note_text_must_be_1_to_2000_characters(int length, bool expectedValid)
    {
        var request = new CreateClaimNoteRequest { Text = new string('n', length) };

        Assert.Equal(expectedValid, Validate(request).Count == 0);
    }

    [Fact]
    public void Status_update_requires_a_status()
    {
        Assert.Contains(nameof(UpdateClaimStatusRequest.Status), Validate(new UpdateClaimStatusRequest()));
    }

    [Fact]
    public void Status_update_reason_is_limited_to_500_characters()
    {
        var request = new UpdateClaimStatusRequest { Status = ClaimStatus.InReview, Reason = new string('r', 501) };

        Assert.Contains(nameof(UpdateClaimStatusRequest.Reason), Validate(request));
    }

    [Fact]
    public void Create_request_has_no_status_property_so_clients_cannot_set_it()
    {
        // OWASP API3: the only way to change status is the adjuster-only PATCH endpoint.
        Assert.Null(typeof(CreateClaimRequest).GetProperty("Status"));
        Assert.Null(typeof(CreateClaimRequest).GetProperty("Id"));
        Assert.Null(typeof(CreateClaimRequest).GetProperty("ClaimNumber"));
    }

    private static List<string> Validate(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return [.. results.SelectMany(r => r.MemberNames)];
    }
}
