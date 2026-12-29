using System.Globalization;
using System.Security.Claims;
using ClaimGuard.Api.Data.Entities;
using ClaimGuard.Api.Dtos;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SecurityClaim = System.Security.Claims.Claim; // not the insurance Claim entity

namespace ClaimGuard.Api.Security;

/// <summary>Issues short-lived, HMAC-SHA256-signed access tokens.</summary>
public sealed class JwtTokenService(JwtOptions options, TimeProvider time)
{
    private readonly SigningCredentials _credentials = new(options.CreateSigningKey(), SecurityAlgorithms.HmacSha256);
    private readonly JsonWebTokenHandler _handler = new();

    public TokenResponse CreateToken(UserAccount user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = time.GetUtcNow().UtcDateTime;
        var lifetime = TimeSpan.FromMinutes(options.AccessTokenMinutes);

        // Deliberately no email or name in the token: tokens end up in logs and browser storage,
        // so they carry identifiers only (no personal data).
        var claims = new List<SecurityClaim>
        {
            new(ClaimNames.Subject, user.Id.ToString()),
            new(ClaimNames.Role, user.Role.ToString()),
            new(ClaimNames.TokenId, Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture))
        };

        if (user.PolicyholderId is { } policyholderId)
        {
            claims.Add(new SecurityClaim(ClaimNames.PolicyholderId, policyholderId.ToString()));
        }

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = now.Add(lifetime),
            SigningCredentials = _credentials
        });

        return new TokenResponse(token, "Bearer", (int)lifetime.TotalSeconds);
    }
}

/// <summary>Claim types used in ClaimGuard tokens. Short JWT names, not the long WS-* URIs.</summary>
public static class ClaimNames
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string TokenId = "jti";
    public const string PolicyholderId = "policyholder_id";
}
