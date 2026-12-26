using System.Text;
using Genealogie.Domain.Accounts;

namespace Genealogie.Infrastructure.PersonalData;

/// <summary>Encrypts each person's data with their own key, and binds the ciphertext to them.</summary>
public sealed class AesGcmPersonalDataProtector(FileDataKeyStore keys) : IPersonalDataProtector
{
    public string Protect(AccountId dataSubject, string payload) =>
        Convert.ToBase64String(AesGcmEnvelope.Seal(keys.GetOrCreate(dataSubject), Encoding.UTF8.GetBytes(payload), dataSubject.Value.ToByteArray()));

    public string Unprotect(AccountId dataSubject, string protectedPayload) =>
        Encoding.UTF8.GetString(AesGcmEnvelope.Open(keys.Get(dataSubject), Convert.FromBase64String(protectedPayload), dataSubject.Value.ToByteArray()));
}
