using System.Net;
using System.Net.Http.Json;
using ClaimGuard.Api.Dtos;

namespace ClaimGuard.IntegrationTests.Policies;

[Collection(SharedDatabase.Name)]
public class PoliciesEndpointsTests(PostgresFixture db)
{
    [Fact]
    public async Task Getting_a_policy_returns_its_details_without_the_policyholder()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var client = factory.CreateClient();
        var policy = await TestData.CreatePolicyAsync(factory, coverageLimit: 2_500m);

        var response = await client.GetAsync($"/api/v1/policies/{policy.Id}");
        var body = await response.Content.ReadAsStringAsync();
        var dto = await response.Content.ReadFromJsonAsync<PolicyResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(dto);
        Assert.Equal(policy.PolicyNumber, dto.PolicyNumber);
        Assert.Equal(2_500m, dto.CoverageLimit);
        Assert.True(dto.IsActive);
        Assert.DoesNotContain("@example.com", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Test Holder", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Getting_an_unknown_policy_returns_404()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/v1/policies/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
