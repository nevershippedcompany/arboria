namespace Genealogie.Domain.Results;

/// <summary>A value that may be absent, used instead of <c>null</c> to make the absence explicit.</summary>
public readonly struct Maybe<T>
{
    private readonly T? value;

    private Maybe(T value)
    {
        this.value = value;
        HasValue = true;
    }

    public bool HasValue { get; }

    public static Maybe<T> None => default;

    public static Maybe<T> Some(T value) => new(value);

    public Result<T> ToResult(Error whenAbsent) => HasValue ? Result<T>.Ok(value!) : Result<T>.Fail(whenAbsent);

    public TOut Match<TOut>(Func<T, TOut> onSome, Func<TOut> onNone) => HasValue ? onSome(value!) : onNone();

    public Maybe<TOut> Map<TOut>(Func<T, TOut> transform) => HasValue ? Maybe<TOut>.Some(transform(value!)) : Maybe<TOut>.None;
}

public static class MaybeExtensions
{
    public static Maybe<T> FirstOrNone<T>(this IEnumerable<T> source)
    {
        foreach (var item in source)
        {
            return Maybe<T>.Some(item);
        }

        return Maybe<T>.None;
    }

    public static async Task<Result<T>> ToResult<T>(this Task<Maybe<T>> maybe, Error whenAbsent) =>
        (await maybe).ToResult(whenAbsent);
}
