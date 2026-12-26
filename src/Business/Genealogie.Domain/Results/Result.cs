namespace Genealogie.Domain.Results;

/// <summary>The outcome of an operation that may fail for a business reason and carries no value.</summary>
public sealed class Result
{
    private static readonly Result Success = new(null);

    private readonly Error? error;

    private Result(Error? error) => this.error = error;

    public bool IsSuccess => error is null;

    public bool IsFailure => !IsSuccess;

    public Error Error => error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result Ok() => Success;

    public static Result<T> Ok<T>(T value) => Result<T>.Ok(value);

    public static Result Fail(Error error) => new(error);

    public TOut Match<TOut>(Func<TOut> onSuccess, Func<Error, TOut> onFailure) =>
        error is null ? onSuccess() : onFailure(error);

    public static implicit operator Result(Error error) => Fail(error);
}

/// <summary>The outcome of an operation that may fail for a business reason and carries a value on success.</summary>
public sealed class Result<T>
{
    private readonly T? value;
    private readonly Error? error;

    private Result(T? value, Error? error)
    {
        this.value = value;
        this.error = error;
    }

    public bool IsSuccess => error is null;

    public bool IsFailure => !IsSuccess;

    public Error Error => error ?? throw new InvalidOperationException("A successful result has no error.");

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(Error error) => new(default, error);

    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        error is null ? onSuccess(value!) : onFailure(error);

    public static implicit operator Result<T>(T value) => Ok(value);

    public static implicit operator Result<T>(Error error) => Fail(error);
}
