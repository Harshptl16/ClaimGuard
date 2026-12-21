using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace ClaimGuard.IntegrationTests.Claims;

[Collection(SharedDatabase.Name)]
public class ClaimsEndpointsTests(PostgresFixture db)
{
    // --- POST /api/v1/claims -----------------------------------------------

    [Fact]
    public async Task Filing_a_claim_returns_201_with_status_Submitted_and_a_location()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;

        var response = await client.PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(policy.Id, amount: 150m));
        var claim = await response.Content.ReadFromJsonAsync<ClaimResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.NotNull(claim);
        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        Assert.Equal(150m, claim.AmountClaimed);
        Assert.Matches("^CLM-[0-9]{8}-[0-9A-F]{6}$", claim.ClaimNumber);
        Assert.Equal(new[] { ClaimStatus.InReview }, claim.AllowedNextStatuses);
    }

    [Fact]
    public async Task Client_supplied_status_and_id_are_ignored_on_create() // OWASP API3
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;
        var attackerChosenId = Guid.NewGuid();

        var response = await client.PostAsJsonAsync("/api/v1/claims", new
        {
            id = attackerChosenId,
            policyId = policy.Id,
            amountClaimed = 99m,
            incidentDate = TestData.Today.AddDays(-1).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            description = "Trying to self-approve this claim.",
            status = "Approved",
            claimNumber = "CLM-HACKED"
        });
        var claim = await response.Content.ReadFromJsonAsync<ClaimResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(claim);
        Assert.Equal(ClaimStatus.Submitted, claim.Status);
        Assert.NotEqual(attackerChosenId, claim.Id);
        Assert.NotEqual("CLM-HACKED", claim.ClaimNumber);
    }

    [Fact]
    public async Task Filing_against_an_unknown_policy_returns_404()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Missing_and_invalid_fields_return_400_validation_problem()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.PostAsJsonAsync("/api/v1/claims", new { amountClaimed = 0, description = "short" });
        var problem = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = problem.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("PolicyId", out _));
        Assert.True(errors.TryGetProperty("AmountClaimed", out _));
        Assert.True(errors.TryGetProperty("IncidentDate", out _));
        Assert.True(errors.TryGetProperty("Description", out _));
    }

    [Fact]
    public async Task Incident_date_in_the_future_returns_400()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;

        var response = await client.PostAsJsonAsync("/api/v1/claims",
            TestData.NewClaimBody(policy.Id, incidentDate: TestData.Today.AddDays(2)));
        var problem = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("IncidentDate", out _));
    }

    [Fact]
    public async Task Incident_date_outside_the_policy_period_returns_400()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory); // policy starts six months ago
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;

        var response = await client.PostAsJsonAsync("/api/v1/claims",
            TestData.NewClaimBody(policy.Id, incidentDate: TestData.Today.AddMonths(-7)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Amount_over_the_coverage_limit_returns_400()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory, coverageLimit: 500m);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;

        var response = await client.PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(policy.Id, amount: 500.01m));
        var problem = await ReadJsonAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("AmountClaimed", out _));
    }

    [Fact]
    public async Task Creating_a_claim_writes_an_audit_entry_without_personal_data()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;

        var claim = await CreateClaimAsync(client, policy.Id);
        var audit = await factory.WithDbAsync(ctx => ctx.AuditLog.Where(a => a.EntityId == claim.Id).ToListAsync());

        var entry = Assert.Single(audit);
        Assert.Equal("ClaimCreated", entry.Action);
        Assert.Equal("Claim", entry.EntityType);
        Assert.Equal($"customer:{customer.User.Id}", entry.Actor); // an ID, never an email or name
        Assert.Null(entry.Details); // the description is never copied into the audit log
    }

    // --- GET /api/v1/claims/{id} -------------------------------------------

    [Fact]
    public async Task Getting_a_claim_returns_it_without_internal_fields() // OWASP API3
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;
        var created = await CreateClaimAsync(client, policy.Id);

        var response = await client.GetAsync($"/api/v1/claims/{created.Id}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(created.ClaimNumber, body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"version\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("policyholder", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@example.com", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Getting_an_unknown_claim_returns_404_problem_details()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.GetAsync($"/api/v1/claims/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_non_guid_id_returns_404_not_a_server_error()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.GetAsync("/api/v1/claims/1%27%20OR%20%271%27=%271"); // ' OR '1'='1

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --- PATCH /api/v1/claims/{id}/status ----------------------------------

    [Fact]
    public async Task A_claim_moves_through_review_to_approval_and_every_change_is_audited()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);

        var review = await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "InReview" });
        var approve = await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status",
            new { status = "Approved", reason = "Receipts match the policy terms." });
        var approved = await approve.Content.ReadFromJsonAsync<ClaimResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, review.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        Assert.NotNull(approved);
        Assert.Equal(ClaimStatus.Approved, approved.Status);
        Assert.Empty(approved.AllowedNextStatuses);
        Assert.Contains(approved.Notes, n => n.Text == "Receipts match the policy terms.");

        var changes = await factory.WithDbAsync(ctx => ctx.AuditLog
            .Where(a => a.EntityId == claim.Id && a.Action == "ClaimStatusChanged")
            .OrderBy(a => a.Id)
            .Select(a => a.Details)
            .ToListAsync());
        Assert.Equal(new[] { "Submitted -> InReview", "InReview -> Approved" }, changes);
    }

    [Fact]
    public async Task Skipping_review_returns_409_and_leaves_the_claim_unchanged()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);

        var response = await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "Approved" });
        var current = await client.GetFromJsonAsync<ClaimResponse>($"/api/v1/claims/{claim.Id}", ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ClaimStatus.Submitted, current!.Status);
    }

    [Fact]
    public async Task A_final_decision_cannot_be_reversed()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);
        await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "InReview" });
        await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "Denied" });

        var response = await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "Approved" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_status_value_returns_400()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);

        var response = await adjuster.PatchAsJsonAsync($"/api/v1/claims/{claim.Id}/status", new { status = "PaidOut" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // --- POST /api/v1/claims/{id}/notes ------------------------------------

    [Fact]
    public async Task Adding_a_note_returns_201_and_the_note_is_stored_as_plain_text()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);
        const string markup = "<script>alert('x')</script> Receipt attached.";

        var response = await client.PostAsJsonAsync($"/api/v1/claims/{claim.Id}/notes", new { text = markup });
        var note = await response.Content.ReadFromJsonAsync<ClaimNoteResponse>(ApiFactory.Json);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(note);
        Assert.Equal(markup, note.Text); // stored as-is; JSON responses are never rendered as HTML
        Assert.Equal("customer", note.Author); // the author's role, not their identity
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task A_note_over_2000_characters_returns_400() // OWASP API4
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var policy = customer.Policy;
        var claim = await CreateClaimAsync(client, policy.Id);

        var response = await client.PostAsJsonAsync($"/api/v1/claims/{claim.Id}/notes", new { text = new string('a', 2001) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_note_on_an_unknown_claim_returns_404()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);

        var response = await client.PostAsJsonAsync($"/api/v1/claims/{Guid.NewGuid()}/notes", new { text = "Hello" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // --- GET /api/v1/claims (queue) ----------------------------------------

    [Fact]
    public async Task Queue_page_size_is_capped_at_50() // OWASP API4
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);

        var page = await adjuster.GetFromJsonAsync<PagedResponse<ClaimQueueItem>>("/api/v1/claims?pageSize=100000", ApiFactory.Json);

        Assert.NotNull(page);
        Assert.Equal(50, page.PageSize);
        Assert.True(page.Items.Count <= 50);
    }

    [Fact]
    public async Task Queue_filters_by_status_oldest_first()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var customer = await TestData.CreateCustomerAsync(factory);
        var client = factory.CreateClientFor(customer.User);
        var adjuster = factory.CreateClientFor((await TestData.CreateStaffAsync(factory, UserRole.Adjuster)).User);
        var policy = customer.Policy;
        var first = await CreateClaimAsync(client, policy.Id);
        var second = await CreateClaimAsync(client, policy.Id);
        await adjuster.PatchAsJsonAsync($"/api/v1/claims/{first.Id}/status", new { status = "InReview" });
        await adjuster.PatchAsJsonAsync($"/api/v1/claims/{second.Id}/status", new { status = "InReview" });

        var page = await adjuster.GetFromJsonAsync<PagedResponse<ClaimQueueItem>>("/api/v1/claims?status=InReview&pageSize=50", ApiFactory.Json);

        Assert.NotNull(page);
        Assert.All(page.Items, item => Assert.Equal(ClaimStatus.InReview, item.Status));
        var ours = page.Items.Where(i => i.Id == first.Id || i.Id == second.Id).Select(i => i.Id).ToList();
        Assert.Equal(new[] { first.Id, second.Id }, ours);
    }

    // --- helpers ------------------------------------------------------------

    private static async Task<ClaimResponse> CreateClaimAsync(HttpClient client, Guid policyId)
    {
        var response = await client.PostAsJsonAsync("/api/v1/claims", TestData.NewClaimBody(policyId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ClaimResponse>(ApiFactory.Json))!;
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());
}
