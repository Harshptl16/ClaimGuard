using System.Net;
using System.Net.Http.Json;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.IntegrationTests.Security;

/// <summary>
/// Object-level (OWASP API1) and function-level (API5) authorization, plus an inventory check that
/// no endpoint is anonymous by accident (API9). Customer A and customer B are always separate people.
/// </summary>
[Collection(SharedDatabase.Name)]
public class AuthorizationTests(PostgresFixture db)
{
    // --- API1: broken object-level authorization (BOLA) ---------------------

    [Fact]
    public async Task Customer_A_cannot_read_customer_Bs_claim_and_gets_the_same_404_as_a_missing_claim()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var (a, b, bClaim) = await TwoCustomersWithAClaimForBAsync(factory);
        var clientA = factory.CreateClientFor(a.User);

        var someoneElses = await clientA.GetAsync($"/api/v1/claims/{bClaim.Id}");
        var nonexistent = await clientA.GetAsync($"/api/v1/claims/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, someoneElses.StatusCode);
                // Identical apart from the per-request traceId, so the response leaks nothing about B's claim.
        Assert.Equal(await WithoutTraceIdAsync(someoneElses), await WithoutTraceIdAsync(nonexistent));
    }

    [Fact]
    public async Task Customer_A_cannot_read_customer_Bs_policy()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var a = await TestData.CreateCustomerAsync(factory);
        var b = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClientFor(a.User).GetAsync($"/api/v1/policies/{b.Policy.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Customer_A_cannot_file_a_claim_on_customer_Bs_policy()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var a = await TestData.CreateCustomerAsync(factory);
        var b = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClientFor(a.User).PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(b.Policy.Id));
        var claimsOnBsPolicy = await factory.WithDbAsync(ctx => ctx.Claims.CountAsync(c => c.PolicyId == b.Policy.Id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, claimsOnBsPolicy);
    }

    [Fact]
    public async Task Customer_A_cannot_add_a_note_to_customer_Bs_claim()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var (a, _, bClaim) = await TwoCustomersWithAClaimForBAsync(factory);

        var response = await factory.CreateClientFor(a.User).PostAsJsonAsync($"/api/v1/claims/{bClaim.Id}/notes", new { text = "Injected note" });
        var notes = await factory.WithDbAsync(ctx => ctx.ClaimNotes.CountAsync(n => n.ClaimId == bClaim.Id));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, notes);
    }

    [Fact]
    public async Task The_owner_and_any_adjuster_can_read_a_claim()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var (_, b, bClaim) = await TwoCustomersWithAClaimForBAsync(factory);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var asOwner = await factory.CreateClientFor(b.User).GetAsync($"/api/v1/claims/{bClaim.Id}");
        var asAdjuster = await factory.CreateClientFor(adjuster.User).GetAsync($"/api/v1/claims/{bClaim.Id}");

        Assert.Equal(HttpStatusCode.OK, asOwner.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asAdjuster.StatusCode);
    }

    // --- API5: broken function-level authorization --------------------------

    [Fact]
    public async Task A_customer_cannot_change_a_claims_status_even_on_their_own_claim()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var (_, b, bClaim) = await TwoCustomersWithAClaimForBAsync(factory);

        var response = await factory.CreateClientFor(b.User).PatchAsJsonAsync($"/api/v1/claims/{bClaim.Id}/status", new { status = "InReview" });
        var status = await factory.WithDbAsync(ctx => ctx.Claims.Where(c => c.Id == bClaim.Id).Select(c => c.Status).SingleAsync());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ClaimStatus.Submitted, status);
    }

    [Fact]
    public async Task A_customer_cannot_see_the_adjuster_queue()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClientFor(customer.User).GetAsync("/api/v1/claims");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_adjuster_cannot_file_claims()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var response = await factory.CreateClientFor(adjuster.User).PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(customer.Policy.Id));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task An_admin_has_no_access_to_claims_or_policies()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var (_, b, bClaim) = await TwoCustomersWithAClaimForBAsync(factory);
        var admin = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Admin)).User);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/v1/claims/{bClaim.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/v1/policies/{b.Policy.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/v1/claims")).StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/v1/claims")]
    [InlineData("GET", "/api/v1/claims/0193e3a4-0000-7000-8000-000000000000")]
    [InlineData("POST", "/api/v1/claims")]
    [InlineData("PATCH", "/api/v1/claims/0193e3a4-0000-7000-8000-000000000000/status")]
    [InlineData("POST", "/api/v1/claims/0193e3a4-0000-7000-8000-000000000000/notes")]
    [InlineData("GET", "/api/v1/policies/0193e3a4-0000-7000-8000-000000000000")]
    public async Task Every_protected_endpoint_returns_401_without_a_token(string method, string url)
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };

        var response = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // --- API9: inventory -----------------------------------------------------

    [Fact]
    public async Task Only_the_allowlisted_endpoints_accept_anonymous_callers()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        string[] allowlist = ["health", "api/v1", "api/v1/auth/token"];

        var anonymous = Endpoints(factory)
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!.Trim('/'))
            .Order()
            .ToList();

        Assert.Equal(allowlist.Order(), anonymous);
    }

    [Fact]
    public async Task Every_controller_action_names_an_explicit_role_policy_or_is_allowlisted()
    {
        await using var factory = new ApiFactory(db.ConnectionString);

        var unprotected = Endpoints(factory)
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is not null)
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Where(e => !e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => !string.IsNullOrEmpty(a.Policy)))
            .Select(e => e.DisplayName)
            .ToList();

        Assert.Empty(unprotected);
    }

    // --- helpers ------------------------------------------------------------

    private static List<RouteEndpoint> Endpoints(ApiFactory factory) =>
        [.. factory.GetService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()];

    private static async Task<(TestCustomer A, TestCustomer B, ClaimResponse BClaim)> TwoCustomersWithAClaimForBAsync(ApiFactory factory)
    {
        var a = await TestData.CreateCustomerAsync(factory);
        var b = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClientFor(b.User).PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(b.Policy.Id));
        response.EnsureSuccessStatusCode();
        var claim = (await response.Content.ReadFromJsonAsync<ClaimResponse>(ApiFactory.Json))!;

        return (a, b, claim);
    }

    private static async Task<string> WithoutTraceIdAsync(HttpResponseMessage response)
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        json.Remove("traceId");
        return json.ToJsonString();
    }
}
