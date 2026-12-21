using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Security;
using ClaimGuard.Api.Services;

namespace ClaimGuard.UnitTests.Services;

/// <summary>
/// The single ownership rule behind every claim and policy query (OWASP API1),
/// tested against in-memory data so each role's view is explicit.
/// </summary>
public class OwnershipTests
{
    private static readonly Guid HolderA = Guid.NewGuid();
    private static readonly Guid HolderB = Guid.NewGuid();

    private static readonly Policy PolicyA = NewPolicy(HolderA);
    private static readonly Policy PolicyB = NewPolicy(HolderB);

    private static readonly Claim ClaimA = NewClaim(PolicyA);
    private static readonly Claim ClaimB = NewClaim(PolicyB);

    private static IQueryable<Policy> Policies => new[] { PolicyA, PolicyB }.AsQueryable();
    private static IQueryable<Claim> Claims => new[] { ClaimA, ClaimB }.AsQueryable();

    [Fact]
    public void A_customer_sees_only_their_own_policies_and_claims()
    {
        var customerA = new FakeUser(UserRole.Customer, HolderA);

        Assert.Equal(new[] { PolicyA }, Policies.VisibleTo(customerA));
        Assert.Equal(new[] { ClaimA }, Claims.VisibleTo(customerA));
    }

    [Fact]
    public void An_adjuster_sees_everything()
    {
        var adjuster = new FakeUser(UserRole.Adjuster, null);

        Assert.Equal(2, Policies.VisibleTo(adjuster).Count());
        Assert.Equal(2, Claims.VisibleTo(adjuster).Count());
    }

    [Fact]
    public void An_admin_sees_no_policies_or_claims()
    {
        var admin = new FakeUser(UserRole.Admin, null);

        Assert.Empty(Policies.VisibleTo(admin));
        Assert.Empty(Claims.VisibleTo(admin));
    }

    [Fact]
    public void A_customer_token_without_a_policyholder_sees_nothing()
    {
        var broken = new FakeUser(UserRole.Customer, null);

        Assert.Empty(Policies.VisibleTo(broken));
        Assert.Empty(Claims.VisibleTo(broken));
    }

    [Fact]
    public void An_anonymous_caller_sees_nothing()
    {
        var anonymous = new FakeUser(null, null);

        Assert.Empty(Policies.VisibleTo(anonymous));
        Assert.Empty(Claims.VisibleTo(anonymous));
    }

    private static Policy NewPolicy(Guid holderId) => new()
    {
        Id = Guid.NewGuid(),
        PolicyNumber = "POL-" + holderId.ToString("N")[..6],
        PolicyholderId = holderId
    };

    private static Claim NewClaim(Policy policy) => new()
    {
        Id = Guid.NewGuid(),
        ClaimNumber = "CLM-TEST",
        Description = "Test claim description",
        PolicyId = policy.Id,
        Policy = policy
    };

    private sealed class FakeUser(UserRole? role, Guid? policyholderId) : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public UserRole? Role => role;
        public Guid? PolicyholderId => policyholderId;
        public bool IsAuthenticated => role is not null;
    }
}
