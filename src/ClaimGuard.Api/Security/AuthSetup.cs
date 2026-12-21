using ClaimGuard.Api.Data.Entities;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace ClaimGuard.Api.Security;

/// <summary>Named authorization policies. Controllers reference these, never raw role strings.</summary>
public static class Policies
{
    public const string Customer = nameof(Customer);
    public const string Adjuster = nameof(Adjuster);
    public const string Admin = nameof(Admin);
    public const string CustomerOrAdjuster = nameof(CustomerOrAdjuster);
}

public static class AuthSetup
{
    public static IServiceCollection AddClaimGuardAuth(this IServiceCollection services, IConfiguration config)
    {
        var jwt = config.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var signingKey = jwt.CreateSigningKey(); // fails fast on a missing or weak key

        services.AddSingleton(jwt);
        services.AddSingleton<JwtTokenService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(bearer =>
            {
                // Keep claim names as issued ("sub", "role") instead of mapping them to long URIs.
                bearer.MapInboundClaims = false;

                // Don't tell callers *why* a token was rejected (e.g. "signature invalid"): that helps attackers.
                bearer.IncludeErrorDetails = false;

                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,

                    // Only HS256 is accepted. Blocks "alg: none" and algorithm-confusion attacks (OWASP API2).
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

                    // Default skew is 5 minutes; 30 seconds keeps a 15-minute token close to 15 minutes.
                    ClockSkew = TimeSpan.FromSeconds(30),

                    NameClaimType = ClaimNames.Subject,
                    RoleClaimType = ClaimNames.Role
                };
            });

        services.AddAuthorizationBuilder()
            // Deny by default: any endpoint without [AllowAnonymous] requires a valid token,
            // so a forgotten attribute can't open a hole (OWASP API5).
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Policies.Customer, p => p.RequireRole(nameof(UserRole.Customer)))
            .AddPolicy(Policies.Adjuster, p => p.RequireRole(nameof(UserRole.Adjuster)))
            .AddPolicy(Policies.Admin, p => p.RequireRole(nameof(UserRole.Admin)))
            .AddPolicy(Policies.CustomerOrAdjuster, p => p.RequireRole(nameof(UserRole.Customer), nameof(UserRole.Adjuster)));

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();

        return services;
    }
}
