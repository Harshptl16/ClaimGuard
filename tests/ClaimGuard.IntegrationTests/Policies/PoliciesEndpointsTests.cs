using System.Net;
using System.Net.Http.Json;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;

namespace ClaimGuard.IntegrationTests.Policies;

[Collection(SharedDatabase.Name)]
public class PoliciesEndpointsTests(PostgresFixture db)
{
    [Fact]
    public async Task A_customer_gets_their_own_policy_without_the_policyholders_personal_data()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory, coverageLimit: 2_500m);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.GetAsync($"/api/v1/policies/{customer.Policy.Id}");
        var body = await response.Content.ReadAsStringAsync();
        var dto = await response.Content.ReadFromJsonAsync<PolicyResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(dto);
        Assert.Equal(customer.Policy.PolicyNumber, dto.PolicyNumber);
        Assert.Equal(2_500m, dto.CoverageLimit);
        Assert.True(dto.IsActive);
        Assert.DoesNotContain("@example.com", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Test Holder", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_adjuster_can_get_any_policy()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var adjuster = await TestData.CreateStaffAsync(factory, UserRole.Adjuster);

        var response = await factory.CreateClientFor(adjuster.User).GetAsync($"/api/v1/policies/{customer.Policy.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Getting_an_unknown_policy_returns_404()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);

        var response = await factory.CreateClientFor(customer.User).GetAsync($"/api/v1/policies/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
