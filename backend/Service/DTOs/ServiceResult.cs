using System.Diagnostics.CodeAnalysis;

namespace Service.DTOs;

public enum ServiceErrorType
{
    Validation,
    Unauthorized,
    Conflict,
    NotFound,
    /// <summary>Signed in, but the role does not allow it (403).</summary>
    Forbidden,
}

/// <param name="Field">Request property the error is about (e.g. "NationalIdentityNumber"), or null.
/// A controller can then answer with a ValidationProblemDetails keyed by that field.</param>
public sealed record ServiceError(ServiceErrorType Type, string Message, string? Field = null);

/// <summary>
/// Outcome of a service call: either a value or an expected error the controller maps to an HTTP status.
/// Unexpected failures are still exceptions.
/// </summary>
public sealed class ServiceResult<T>
{
    private ServiceResult(T? value, ServiceError? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public ServiceError? Error { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Error is null;

    public static ServiceResult<T> Success(T value) => new(value, null);

    public static ServiceResult<T> Failure(ServiceErrorType type, string message) => new(default, new ServiceError(type, message));

    /// <summary>An error about one request property (see <see cref="ServiceError.Field"/>).</summary>
    public static ServiceResult<T> FieldFailure(ServiceErrorType type, string field, string message) =>
        new(default, new ServiceError(type, message, field));
}
