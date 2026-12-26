using FluentAssertions;
using Genealogie.Domain.Results;
using Genealogie.Domain.Tests.Shared;

namespace Genealogie.Domain.Tests.Results;

public class ResultCombinatorsTests
{
    private static readonly Error Failure = new("test.failure", "It failed.");

    [Fact]
    public void Bind_chains_a_step_on_success()
    {
        var result = Result.Ok(2).Bind(value => Result.Ok(value * 10));

        result.ShouldSucceed().Should().Be(20);
    }

    [Fact]
    public void Bind_stops_at_the_first_failure()
    {
        var called = false;

        var result = Result<int>.Fail(Failure).Bind(value =>
        {
            called = true;
            return Result.Ok(value);
        });

        result.ShouldFail().Should().Be(Failure);
        called.Should().BeFalse();
    }

    [Fact]
    public void Map_transforms_the_value_of_a_success()
    {
        Result.Ok(2).Map(value => value.ToString(System.Globalization.CultureInfo.InvariantCulture)).ShouldSucceed().Should().Be("2");
    }

    [Fact]
    public void Then_runs_its_side_effect_on_success_only()
    {
        var seen = new List<int>();

        Result.Ok(1).Then(seen.Add);
        Result<int>.Fail(Failure).Then(seen.Add);

        seen.Should().Equal(1);
    }

    [Fact]
    public void ToResult_keeps_only_the_outcome()
    {
        Result<int>.Fail(Failure).ToResult().ShouldFail().Should().Be(Failure);
        Result.Ok(1).ToResult().IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task An_asynchronous_chain_reads_as_a_single_pipeline()
    {
        var result = await Result.Ok(1)
            .Bind(value => Task.FromResult(Result.Ok(value + 1)))
            .Map(value => value * 3)
            .Then(_ => Task.CompletedTask);

        result.ShouldSucceed().Should().Be(6);
    }

    [Fact]
    public async Task An_asynchronous_chain_stops_at_the_first_failure()
    {
        var result = await Result.Ok(1)
            .Bind(_ => Task.FromResult(Result<int>.Fail(Failure)))
            .Map(value => value * 3);

        result.ShouldFail().Should().Be(Failure);
    }
}
