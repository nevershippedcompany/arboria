using System.Security.Cryptography;
using Genealogie.Domain.Accounts;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.PersonalData;

/// <summary>
/// Keeps one data key per person, wrapped with the master key. Deleting a person's key file makes all their
/// data unreadable (crypto-shredding) without touching the event log.
/// </summary>
public sealed class FileDataKeyStore(IOptions<PersonalDataEncryptionOptions> options)
{
    private const int KeySize = 32;

    private readonly byte[] masterKey = Convert.FromBase64String(options.Value.MasterKey);
    private readonly string directory = options.Value.KeyDirectory;
    private readonly Lock gate = new();

    public byte[] GetOrCreate(AccountId dataSubject)
    {
        lock (gate)
        {
            return File.Exists(PathOf(dataSubject)) ? Get(dataSubject) : Create(dataSubject);
        }
    }

    public byte[] Get(AccountId dataSubject)
    {
        var path = PathOf(dataSubject);

        return File.Exists(path)
            ? AesGcmEnvelope.Open(masterKey, File.ReadAllBytes(path), dataSubject.Value.ToByteArray())
            : throw new InvalidOperationException($"The data key of {dataSubject} no longer exists: their personal data was erased.");
    }

    private byte[] Create(AccountId dataSubject)
    {
        var key = RandomNumberGenerator.GetBytes(KeySize);

        Directory.CreateDirectory(directory);
        var path = PathOf(dataSubject);
        var temporary = path + ".staging";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(AesGcmEnvelope.Seal(masterKey, key, dataSubject.Value.ToByteArray()));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path);
            return key;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private string PathOf(AccountId dataSubject) => Path.Combine(directory, $"{dataSubject}.key");
}
