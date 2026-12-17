namespace ClaimGuard.Api.Services;

/// <summary>Clamps paging input so no caller can request an unbounded page (OWASP API4).</summary>
public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 50;

    public static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (Math.Max(1, page), pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize));
}
