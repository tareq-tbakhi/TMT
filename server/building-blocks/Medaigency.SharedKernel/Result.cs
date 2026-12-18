using System.Diagnostics.CodeAnalysis;

namespace Medaigency.SharedKernel;

public sealed record Error(string Code, string Message)
{
    public const string NotFoundCode = "not_found";
    public const string ValidationCode = "validation";
    public const string ConflictCode = "conflict";

    public static readonly Error NotFound = new(NotFoundCode, "The item was not found.");

    public static Error Validation(string message) => new(ValidationCode, message);

    public static Error Conflict(string message) => new(ConflictCode, message);
}

/// <summary>Outcome of a use case: success or an error, never an exception for expected failures.</summary>
public readonly record struct Result
{
    private Result(Error? error) => Error = error;

    public Error? Error { get; }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static Result Success() => new(null);

    public static Result Failure(Error error) => new(error);
}

/// <summary>Outcome of a use case that returns a value.</summary>
public readonly record struct Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }

    public Error? Error { get; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    public static Result<T> Success(T value) => new(value, null);

    public static Result<T> Failure(Error error) => new(default, error);
}
