using System.Globalization;
using System.Security.Cryptography;

namespace ClaimGuard.Api.Services;

public static class ClaimNumberGenerator
{
    /// <summary>
    /// Creates a human-readable claim number like CLM-20261217-A1B2C3. The suffix comes from a
    /// cryptographic RNG, so claim numbers can't be guessed from one another.
    /// </summary>
    public static string Next(DateTimeOffset now) =>
        string.Create(CultureInfo.InvariantCulture, $"CLM-{now.UtcDateTime:yyyyMMdd}-{RandomNumberGenerator.GetHexString(6)}");
}
