using ClaimGuard.Api.Services;

namespace ClaimGuard.UnitTests.Services;

public class ClaimNumberGeneratorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Uses_the_CLM_date_and_random_suffix_format()
    {
        var number = ClaimNumberGenerator.Next(Now);

        Assert.Matches("^CLM-20261217-[0-9A-F]{6}$", number);
    }

    [Fact]
    public void Uses_the_UTC_date_even_when_the_input_has_an_offset()
    {
        // 11pm on Dec 17 in Windsor (UTC-5) is already Dec 18 in UTC.
        var windsorLateEvening = new DateTimeOffset(2026, 12, 17, 23, 0, 0, TimeSpan.FromHours(-5));

        Assert.StartsWith("CLM-20261218-", ClaimNumberGenerator.Next(windsorLateEvening), StringComparison.Ordinal);
    }

    [Fact]
    public void Generates_distinct_numbers()
    {
        var numbers = Enumerable.Range(0, 200).Select(_ => ClaimNumberGenerator.Next(Now)).ToList();

        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }
}
