using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace Tcms.Identity;

/// <summary>
/// Seals and opens an identity provider's client secret or bind password — the Java <c>ProviderSecrets</c>: AES-256-GCM,
/// stored as a 12-byte nonce, then the ciphertext, then the full 16-byte tag, under
/// <see cref="ProviderSecretOptions.ProviderSecretKey"/> (plan 026 §5, D14).
/// </summary>
/// <remarks>
/// <para><b>Encrypted, not hashed</b>, unlike every other credential in the schema: a token exchange and a directory bind
/// <em>present</em> the value, so the stored form cannot be one-way. A stolen database alone is not enough; a stolen
/// database plus the environment is.</para>
/// <para>Neither message names a value: a failure here means the key changed or the row was altered, and printing what was
/// opened would put a secret into the log somebody is already reading.</para>
/// </remarks>
public sealed class ProviderSecrets(IOptions<ProviderSecretOptions> options)
{
    private const int NonceBytes = 12;

    private const int TagBytes = 16;

    /// <returns>nonce ‖ ciphertext ‖ tag, or null for a blank value — a public client, or an anonymous search.</returns>
    public byte[]? Seal(string? plaintext)
    {
        if (string.IsNullOrWhiteSpace(plaintext))
        {
            return null;
        }

        var clear = Encoding.UTF8.GetBytes(plaintext);
        var stored = new byte[NonceBytes + clear.Length + TagBytes];
        var nonce = stored.AsSpan(0, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(KeyBytes(), TagBytes);
        aes.Encrypt(nonce, clear, stored.AsSpan(NonceBytes, clear.Length), stored.AsSpan(NonceBytes + clear.Length, TagBytes));
        return stored;
    }

    /// <returns>The plaintext for the length of one exchange or bind, or null when nothing is stored.</returns>
    /// <exception cref="InvalidOperationException">The value is not one this key sealed.</exception>
    public string? Open(byte[]? stored)
    {
        if (stored is null)
        {
            return null;
        }

        if (stored.Length < NonceBytes + TagBytes)
        {
            throw new InvalidOperationException("A provider secret is too short to hold a nonce and a tag.");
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
                "A provider secret could not be opened — the key has changed, the row was altered, or this database was "
                + "restored across a key rotation.",
                mismatch);
        }

        return Encoding.UTF8.GetString(clear);
    }

    private byte[] KeyBytes() => Convert.FromBase64String(options.Value.ProviderSecretKey.Trim());
}
