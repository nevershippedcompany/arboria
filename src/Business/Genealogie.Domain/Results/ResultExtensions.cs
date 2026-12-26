namespace Genealogie.Domain.Results;

/// <summary>
/// Monadic combinators over <see cref="Result"/> and <see cref="Result{T}"/>, in synchronous and asynchronous
/// forms. A failure short-circuits the chain: the following steps are skipped and the failure is returned as is.
/// </summary>
public static class ResultExtensions
{
    public static Result<TOut> Bind<TIn, TOut>(this Result<TIn> result, Func<TIn, Result<TOut>> next) =>
        result.Match(next, Result<TOut>.Fail);

    public static Result Bind<TIn>(this Result<TIn> result, Func<TIn, Result> next) =>
        result.Match(next, Result.Fail);

    public static Result Bind(this Result result, Func<Result> next) =>
        result.Match(next, Result.Fail);

    public static async Task<Result<TOut>> Bind<TOut>(this Task<Result> result, Func<Task<Result<TOut>>> next) =>
        await (await result).Match(next, error => Task.FromResult(Result<TOut>.Fail(error)));

    public static Result<TOut> Bind<TOut>(this Result result, Func<Result<TOut>> next) =>
        result.Match(next, Result<TOut>.Fail);

    public static Task<Result<TOut>> Bind<TIn, TOut>(this Result<TIn> result, Func<TIn, Task<Result<TOut>>> next) =>
        result.Match(next, error => Task.FromResult(Result<TOut>.Fail(error)));

    public static Task<Result> Bind<TIn>(this Result<TIn> result, Func<TIn, Task<Result>> next) =>
        result.Match(next, error => Task.FromResult(Result.Fail(error)));

    public static async Task<Result<TOut>> Bind<TIn, TOut>(this Task<Result<TIn>> result, Func<TIn, Result<TOut>> next) =>
        (await result).Bind(next);

    public static async Task<Result<TOut>> Bind<TIn, TOut>(this Task<Result<TIn>> result, Func<TIn, Task<Result<TOut>>> next) =>
        await (await result).Bind(next);

    public static async Task<Result> Bind<TIn>(this Task<Result<TIn>> result, Func<TIn, Task<Result>> next) =>
        await (await result).Bind(next);

    public static Result<TOut> Map<TIn, TOut>(this Result<TIn> result, Func<TIn, TOut> transform) =>
        result.Match(value => Result<TOut>.Ok(transform(value)), Result<TOut>.Fail);

    public static Result<TOut> Map<TOut>(this Result result, Func<TOut> produce) =>
        result.Match(() => Result<TOut>.Ok(produce()), Result<TOut>.Fail);

    public static async Task<Result<TOut>> Map<TIn, TOut>(this Task<Result<TIn>> result, Func<TIn, TOut> transform) =>
        (await result).Map(transform);

    public static async Task<Result<TOut>> Map<TOut>(this Task<Result> result, Func<TOut> produce) =>
        (await result).Map(produce);

    public static Task<Result<TOut>> Map<TIn, TOut>(this Result<TIn> result, Func<TIn, Task<TOut>> transform) =>
        result.Bind(async value => Result<TOut>.Ok(await transform(value)));

    public static Task<Result<TOut>> Map<TOut>(this Result result, Func<Task<TOut>> produce) =>
        result.Match(
            async () => Result<TOut>.Ok(await produce()),
            error => Task.FromResult(Result<TOut>.Fail(error)));

    public static async Task<Result<TOut>> Map<TIn, TOut>(this Task<Result<TIn>> result, Func<TIn, Task<TOut>> transform) =>
        await (await result).Map(transform);

    public static Result<T> Then<T>(this Result<T> result, Action<T> sideEffect) =>
        result.Map(value =>
        {
            sideEffect(value);
            return value;
        });

    public static Task<Result<T>> Then<T>(this Result<T> result, Func<T, Task> sideEffect) =>
        result.Bind(async value =>
        {
            await sideEffect(value);
            return Result<T>.Ok(value);
        });

    public static async Task<Result<T>> Then<T>(this Task<Result<T>> result, Func<T, Task> sideEffect) =>
        await (await result).Then(sideEffect);

    public static Result ToResult<T>(this Result<T> result) =>
        result.Match(_ => Result.Ok(), Result.Fail);

    public static async Task<Result> ToResult<T>(this Task<Result<T>> result) =>
        (await result).ToResult();
}
