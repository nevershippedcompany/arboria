using System.Security.Cryptography;

namespace Genealogie.Infrastructure.PersonalData;

/// <summary>Authenticated encryption laid out as nonce ‖ ciphertext ‖ tag.</summary>
internal static class AesGcmEnvelope
{
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public static byte[] Seal(byte[] key, byte[] plaintext, byte[] associatedData)
    {
        var sealedData = new byte[NonceSize + plaintext.Length + TagSize];
        var nonce = sealedData.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, sealedData.AsSpan(NonceSize, plaintext.Length), sealedData.AsSpan(NonceSize + plaintext.Length), associatedData);
        return sealedData;
    }

    public static byte[] Open(byte[] key, byte[] sealedData, byte[] associatedData)
    {
        var plaintext = new byte[sealedData.Length - NonceSize - TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(
            sealedData.AsSpan(0, NonceSize),
            sealedData.AsSpan(NonceSize, plaintext.Length),
            sealedData.AsSpan(NonceSize + plaintext.Length),
            plaintext,
            associatedData);
        return plaintext;
    }
}
