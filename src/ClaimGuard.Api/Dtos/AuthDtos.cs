using System.ComponentModel.DataAnnotations;

namespace ClaimGuard.Api.Dtos;

public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    [StringLength(320)]
    public string? Email { get; init; }

    /// <summary>
    /// Capped at 256 characters: hashing is deliberately slow, so an unbounded password would let
    /// one request burn a lot of CPU (OWASP API4).
    /// </summary>
    [Required]
    [StringLength(256, MinimumLength = 1)]
    public string? Password { get; init; }
}

/// <param name="AccessToken">Signed JWT. Send it as "Authorization: Bearer &lt;token&gt;".</param>
/// <param name="TokenType">Always "Bearer".</param>
/// <param name="ExpiresIn">Lifetime in seconds.</param>
public sealed record TokenResponse(string AccessToken, string TokenType, int ExpiresIn);
