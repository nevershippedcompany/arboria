using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.PersonalData;

/// <summary>Local development only: stores personal data in clear so that events are easy to read.</summary>
public sealed class PlaintextPersonalDataProtector : IPersonalDataProtector
{
    public string Protect(AccountId dataSubject, string payload) => payload;

    public string Unprotect(AccountId dataSubject, string protectedPayload) => protectedPayload;
}
