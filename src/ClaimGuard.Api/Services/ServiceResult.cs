namespace ClaimGuard.Api.Services;

public enum ServiceError
{
    None,
    NotFound,
    Conflict,
    Invalid,
    Unauthorized
}

/// <summary>
/// Outcome of a service call. Services return expected failures as values rather than exceptions;
/// controllers turn them into the right HTTP status and ProblemDetails body.
/// </summary>
public sealed record ServiceResult<T>
{
    public T? Value { get; private init; }

    public ServiceError Error { get; private init; }

    public string? Message { get; private init; }

    /// <summary>For <see cref="ServiceError.Invalid"/>: the request field the error belongs to.</summary>
    public string? Field { get; private init; }

    public bool Succeeded => Error == ServiceError.None;

#pragma warning disable CA1000 // Static factory members on a generic type are the clearest API here.
    public static ServiceResult<T> Ok(T value) => new() { Value = value };

    public static ServiceResult<T> NotFound(string message) => new() { Error = ServiceError.NotFound, Message = message };

    public static ServiceResult<T> Conflict(string message) => new() { Error = ServiceError.Conflict, Message = message };

    public static ServiceResult<T> Unauthorized(string message) => new() { Error = ServiceError.Unauthorized, Message = message };

    public static ServiceResult<T> Invalid(string field, string message) =>
        new() { Error = ServiceError.Invalid, Field = field, Message = message };
#pragma warning restore CA1000
}
