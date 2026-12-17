using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Services;

namespace ClaimGuard.UnitTests.Services;

public class ClaimStatusMachineTests
{
    [Theory]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.InReview)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.Denied)]
    public void Allows_the_documented_lifecycle(ClaimStatus from, ClaimStatus to)
    {
        Assert.True(ClaimStatusMachine.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Approved)]   // skipping review
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Denied)]
    [InlineData(ClaimStatus.Submitted, ClaimStatus.Submitted)]
    [InlineData(ClaimStatus.InReview, ClaimStatus.Submitted)]   // going backwards
    [InlineData(ClaimStatus.Approved, ClaimStatus.Denied)]      // reversing a decision
    [InlineData(ClaimStatus.Denied, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.InReview)]
    public void Rejects_every_other_transition(ClaimStatus from, ClaimStatus to)
    {
        Assert.False(ClaimStatusMachine.CanTransition(from, to));
    }

    [Theory]
    [InlineData(ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Denied)]
    public void Approved_and_denied_are_final(ClaimStatus status)
    {
        Assert.True(ClaimStatusMachine.IsFinal(status));
        Assert.Empty(ClaimStatusMachine.AllowedNext(status));
    }

    [Fact]
    public void Every_status_has_a_defined_set_of_next_statuses()
    {
        foreach (var status in Enum.GetValues<ClaimStatus>())
        {
            Assert.NotNull(ClaimStatusMachine.AllowedNext(status));
        }
    }

    [Fact]
    public void Allowed_next_list_cannot_be_modified_by_callers()
    {
        var next = ClaimStatusMachine.AllowedNext(ClaimStatus.InReview);

        Assert.False(next is ClaimStatus[], "Callers must not get the internal array.");
        Assert.Equal(2, next.Count);
    }
}
