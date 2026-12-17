using ClaimGuard.Api.Services;

namespace ClaimGuard.UnitTests.Services;

public class PagingTests
{
    [Theory]
    [InlineData(1, 20, 1, 20)]       // normal request is unchanged
    [InlineData(3, 50, 3, 50)]       // exactly the maximum is allowed
    [InlineData(1, 51, 1, 50)]       // one over the maximum is clamped
    [InlineData(1, 100000, 1, 50)]   // huge page sizes are clamped (OWASP API4)
    [InlineData(0, 20, 1, 20)]       // page 0 becomes page 1
    [InlineData(-5, 20, 1, 20)]      // negative pages become page 1
    [InlineData(1, 0, 1, 20)]        // zero page size falls back to the default
    [InlineData(1, -10, 1, 20)]      // negative page size falls back to the default
    public void Normalizes_page_and_page_size(int page, int pageSize, int expectedPage, int expectedPageSize)
    {
        var (actualPage, actualPageSize) = Paging.Normalize(page, pageSize);

        Assert.Equal(expectedPage, actualPage);
        Assert.Equal(expectedPageSize, actualPageSize);
    }
}
