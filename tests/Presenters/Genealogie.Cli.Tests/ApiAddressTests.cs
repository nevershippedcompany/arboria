using FluentAssertions;

namespace Genealogie.Cli.Tests;

public sealed class ApiAddressTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Localhost_is_called_when_no_environment_is_named(string? value)
    {
        ApiAddress.Parse(value).Should().Be(ApiAddress.Default);
    }

    [Theory]
    [InlineData("http://localhost:5287", "http://localhost:5287/")]
    [InlineData("https://preview.example.ts.net/", "https://preview.example.ts.net/")]
    [InlineData("https://example.com/genealogie", "https://example.com/genealogie/")]
    public void The_named_environment_is_called(string value, string expected)
    {
        ApiAddress.Parse(value).Should().Be(new Uri(expected));
    }

    [Theory]
    [InlineData("localhost:5287")]
    [InlineData("ftp://example.com")]
    [InlineData("not an address")]
    public void An_address_that_is_not_http_is_rejected(string value)
    {
        ApiAddress.Parse(value).Should().BeNull();
    }
}
