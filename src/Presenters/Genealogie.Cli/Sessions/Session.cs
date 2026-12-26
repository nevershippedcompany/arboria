namespace Genealogie.Cli.Sessions;

/// <summary>
/// The access token of the person logged in to one environment, the key that renews it once it expires, and whose
/// they are.
/// </summary>
public sealed record Session(string AccessToken, string SessionKey, string Email);
