namespace Genealogie.Application.Sharing;

public interface IShareLinkSecrets
{
    /// <returns>A new secret that cannot be guessed.</returns>
    string Generate();

    /// <returns>What is kept of a secret: it recognises the secret without giving it away.</returns>
    string Fingerprint(string secret);

    bool Matches(string secret, string fingerprint);
}
