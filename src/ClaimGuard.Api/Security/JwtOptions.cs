using Microsoft.IdentityModel.Tokens;

namespace ClaimGuard.Api.Security;

/// <summary>
/// JWT settings, bound from the "Jwt" configuration section. The signing key never lives in
/// appsettings.json: it comes from user-secrets locally, .env for docker compose, and Key Vault in Azure.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>HMAC-SHA256 needs at least 256 bits of key material.</summary>
    public const int MinimumKeyBytes = 32;

    public string Issuer { get; set; } = "claimguard-api";

    public string Audience { get; set; } = "claimguard-clients";

    /// <summary>Base64-encoded random key, at least 32 bytes once decoded.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Short-lived access tokens limit how long a stolen token is useful (OWASP API2).</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Decodes and checks the signing key. Called at startup so a weak or missing key stops the app.</summary>
    public SymmetricSecurityKey CreateSigningKey()
    {
        if (string.IsNullOrWhiteSpace(SigningKey))
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is missing. See README → Run it for how to generate one and set it with user-secrets.");
        }

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(SigningKey);
        }
        catch (FormatException ex)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be Base64-encoded.", ex);
        }

        if (bytes.Length < MinimumKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey must decode to at least {MinimumKeyBytes} bytes (256 bits); it decodes to {bytes.Length}.");
        }

        return new SymmetricSecurityKey(bytes);
    }
}
