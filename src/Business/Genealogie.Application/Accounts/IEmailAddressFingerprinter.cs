using Genealogie.Domain.Accounts;

namespace Genealogie.Application.Accounts;

/// <summary>
/// Turns an email address into a stable identifier that does not reveal it, so that events can be tagged — and
/// the uniqueness of an address enforced — without writing the address in clear in the tags.
/// </summary>
public interface IEmailAddressFingerprinter
{
    string Fingerprint(EmailAddress email);
}
