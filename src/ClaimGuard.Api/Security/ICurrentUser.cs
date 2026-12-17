namespace ClaimGuard.Api.Security;

/// <summary>
/// Who is making the current request. Services ask this instead of reading HttpContext directly,
/// so Sprint 2 can swap in the JWT-backed implementation without touching business logic.
/// </summary>
public interface ICurrentUser
{
    string Name { get; }

    bool IsAuthenticated { get; }
}

/// <summary>Sprint 1 placeholder: there is no sign-in yet, so every caller is anonymous.</summary>
public sealed class AnonymousCurrentUser : ICurrentUser
{
    public string Name => "anonymous";

    public bool IsAuthenticated => false;
}
