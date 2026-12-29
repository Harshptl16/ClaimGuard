using System.Text.Json.Serialization;
using ClaimGuard.Api.Data;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Security;
using ClaimGuard.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Don't advertise the web server (OWASP API8).
builder.WebHost.ConfigureKestrel(kestrel => kestrel.AddServerHeader = false);

// --- Services -------------------------------------------------------------

// RFC 7807 ProblemDetails for every error response. No stack traces leave the API (OWASP API8).
builder.Services.AddProblemDetails();

// Enums travel as strings ("InReview"), never as numbers.
builder.Services.AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// OpenAPI document at /openapi/v1.json, browsable with Swagger UI at /swagger (Development only).
// The transformer adds Swagger's "Authorize" button for pasting a JWT.
builder.Services.AddOpenApi(openApi => openApi.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

// JWT bearer authentication, role policies and deny-by-default authorization (OWASP API2, API5).
// Fails at startup if Jwt:SigningKey is missing or shorter than 256 bits.
builder.Services.AddClaimGuardAuth(builder.Configuration);

// Per-caller rate limiting (OWASP API4). Limits come from configuration so tests can lower them.
builder.Services.AddClaimGuardRateLimiting(builder.Configuration);

// PostgreSQL through EF Core: parameterized queries only, no string-built SQL.
// Locally the connection string comes from user-secrets or docker compose; in Azure, from Key Vault.
var connectionString = builder.Configuration.GetConnectionString("ClaimGuard");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'ClaimGuard' is missing. See README → Run it for how to set it with user-secrets.");
}

builder.Services.AddDbContext<ClaimGuardDbContext>(options => options.UseNpgsql(connectionString));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher<UserAccount>, PasswordHasher<UserAccount>>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ClaimService>();
builder.Services.AddScoped<PolicyService>();

// Liveness check used by Docker and Azure.
builder.Services.AddHealthChecks();

var app = builder.Build();

// --- Middleware pipeline (order matters) ----------------------------------

app.UseExceptionHandler();          // unhandled exceptions -> generic 500 ProblemDetails
app.UseStatusCodePages();           // bare 4xx/5xx -> ProblemDetails body

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(swagger => swagger.SwaggerEndpoint("/openapi/v1.json", "ClaimGuard API v1"));
}
else
{
    // TLS terminates at the Azure ingress; HSTS tells browsers to stay on HTTPS.
    app.UseHsts();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseAuthentication();            // validates the JWT, if any, and sets HttpContext.User
app.UseRateLimiter();               // after authentication, so signed-in callers are limited per user
app.UseAuthorization();             // enforces role policies and the deny-by-default fallback

// --- Endpoints ------------------------------------------------------------

// The only anonymous endpoints: health, API info, sign-in and (in Development) the OpenAPI document.
app.MapHealthChecks("/health").AllowAnonymous().DisableRateLimiting();

app.MapGet("/api/v1", () => Results.Ok(new
    {
        name = "ClaimGuard API",
        version = "v1",
        status = "Sprint 2"
    }))
    .WithName("GetApiInfo")
    .AllowAnonymous();

app.MapControllers();

// Applies migrations (Development and Testing only) and seeds synthetic data (Development only).
await app.PrepareDatabaseAsync();

await app.RunAsync();

// Exposes Program to WebApplicationFactory in the integration tests.
public partial class Program;
