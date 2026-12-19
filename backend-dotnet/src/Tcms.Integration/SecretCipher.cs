using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Tcms.Integration;

/// <summary>
/// Seals and opens a channel's webhook or a person's tracker token — the Java <c>SecretCipher</c>: AES-256-GCM, stored as a
/// 12-byte nonce, then the ciphertext, then the 16-byte tag, under <c>Tcms:Integration:SecretKey</c> (plan 029 D5). Encrypted
/// and not hashed, because the server has to present the value. No message names a value.
/// </summary>
internal sealed class SecretCipher(IOptions<IntegrationOptions> options)
{
    private const int NonceBytes = 12;

    private const int TagBytes = 16;

    public byte[] Encrypt(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var clear = Encoding.UTF8.GetBytes(plaintext);
        var stored = new byte[NonceBytes + clear.Length + TagBytes];
        var nonce = stored.AsSpan(0, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(KeyBytes(), TagBytes);
        aes.Encrypt(nonce, clear, stored.AsSpan(NonceBytes, clear.Length), stored.AsSpan(NonceBytes + clear.Length, TagBytes));
        return stored;
    }

    /// <exception cref="InvalidOperationException">The value is not one this key sealed.</exception>
    public string Decrypt(byte[] stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (stored.Length < NonceBytes + TagBytes)
        {
            throw new InvalidOperationException("A channel secret is too short to hold a nonce and a tag.");
        }

        var cipherLength = stored.Length - NonceBytes - TagBytes;
        var clear = new byte[cipherLength];
        try
        {
            using var aes = new AesGcm(KeyBytes(), TagBytes);
            aes.Decrypt(
                stored.AsSpan(0, NonceBytes),
                stored.AsSpan(NonceBytes, cipherLength),
                stored.AsSpan(NonceBytes + cipherLength, TagBytes),
                clear);
        }
        catch (AuthenticationTagMismatchException mismatch)
        {
            throw new InvalidOperationException(
                "A channel secret could not be decrypted — the key has changed, the row was altered, or this database was "
                + "restored across a key rotation.",
                mismatch);
        }

        return Encoding.UTF8.GetString(clear);
    }

    private byte[] KeyBytes() => Convert.FromBase64String(options.Value.SecretKey.Trim());
}
