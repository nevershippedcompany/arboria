using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.PersonalData;

/// <summary>Protects the serialized payload of an event holding a person's data before it is stored.</summary>
public interface IPersonalDataProtector
{
    string Protect(AccountId dataSubject, string payload);

    string Unprotect(AccountId dataSubject, string protectedPayload);
}
