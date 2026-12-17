namespace ClaimGuard.Api.Data.Entities;

public class ClaimNote
{
    public Guid Id { get; set; }

    public Guid ClaimId { get; set; }

    public Claim? Claim { get; set; }

    /// <summary>Who wrote the note. Until Sprint 2 adds sign-in, this is "anonymous".</summary>
    public required string Author { get; set; }

    /// <summary>Free text, stored and returned as plain text. Never rendered as HTML.</summary>
    public required string Text { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
