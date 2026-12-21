using System.Security.Cryptography;
using System.Text;

namespace Tcms.Tenancy;

/// <summary>
/// Seals and opens a secret the server has to present again — a channel's webhook, a person's tracker token, a server agent's
/// model key: AES-256-GCM, stored as a 12-byte nonce, then the ciphertext, then the 16-byte tag (plan 029 D5). Keyed by its
/// caller: each module passes its own key, so one module's rows are not opened by another's. No message names a value.
/// </summary>
/// <param name="base64Key">The base64 of the 32-byte key.</param>
public sealed class SecretCipher(string base64Key)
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
            throw new InvalidOperationException("A stored secret is too short to hold a nonce and a tag.");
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
                "A stored secret could not be decrypted — the key has changed, the row was altered, or this database was "
                + "restored across a key rotation.",
                mismatch);
        }

        return Encoding.UTF8.GetString(clear);
    }

    private byte[] KeyBytes() => Convert.FromBase64String(base64Key.Trim());
}
