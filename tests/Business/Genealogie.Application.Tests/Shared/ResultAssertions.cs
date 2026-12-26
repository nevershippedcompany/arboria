using Genealogie.Domain.Results;

namespace Genealogie.Application.Tests.Shared;

public static class ResultAssertions
{
    public static T ShouldSucceed<T>(this Result<T> result) =>
        result.Match(value => value, error => throw new Xunit.Sdk.XunitException($"Expected a success but got {error}."));

    public static void ShouldSucceed(this Result result) =>
        result.Match(() => 0, error => throw new Xunit.Sdk.XunitException($"Expected a success but got {error}."));

    public static Error ShouldFail<T>(this Result<T> result) =>
        result.Match(value => throw new Xunit.Sdk.XunitException($"Expected a failure but got {value}."), error => error);

    public static Error ShouldFail(this Result result) =>
        result.Match(() => throw new Xunit.Sdk.XunitException("Expected a failure but got a success."), error => error);
}
