namespace Genealogie.Cli;

/// <summary>Where the Arboria API is reached: localhost, unless <c>GENEALOGIE_API_URL</c> names another environment.</summary>
public static class ApiAddress
{
    public const string Variable = "GENEALOGIE_API_URL";

    public static readonly Uri Default = new("http://localhost:5287/");

    /// <returns>The address to call, or <c>null</c> when the variable does not hold a valid one.</returns>
    public static Uri? FromEnvironment() => Parse(Environment.GetEnvironmentVariable(Variable) ?? Environment.GetEnvironmentVariable("PUBLIC_URL"));

    public static Uri? Parse(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Default
        : Uri.TryCreate(value.Trim(), UriKind.Absolute, out var address) && address.Scheme is "http" or "https"
            // The trailing slash keeps a path prefix (a relay under /genealogie, …) when relative paths are resolved.
            ? new Uri(address.AbsoluteUri.TrimEnd('/') + "/")
            : null;
}
