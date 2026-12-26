using Genealogie.Application.Common;
using Genealogie.Domain.Results;

namespace Genealogie.Api.Tests.Shared;

public sealed class FakeClock : IClock
{
    public DateTimeOffset Now { get; set; } = new(2026, 9, 26, 10, 0, 0, TimeSpan.Zero);
}

public sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("genealogie-api-tests-").FullName;

    public string File(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose() => Directory.Delete(Path, recursive: true);
}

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
