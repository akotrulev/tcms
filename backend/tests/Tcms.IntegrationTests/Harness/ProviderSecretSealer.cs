using System.Security.Cryptography;
using System.Text;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Seals a provider secret as the target stores one, so a seeded provider row carries a bind password or client
/// secret the backend can open: AES-256-GCM, a 12-byte nonce, then the ciphertext, then the 16-byte tag — the Java
/// <c>ProviderSecrets</c> layout — under <see cref="IntegrationSuite.ProviderSecretKey"/>. On .NET that key is the
/// host's <c>Tcms:Auth:ProviderSecretKey</c> (base64 of 32 bytes), so B4 reads this layout (plan 026 D14).
/// </summary>
public static class ProviderSecretSealer
{
    private const int NonceBytes = 12;
    private const int TagBytes = 16;

    public static byte[] Seal(string base64Key, string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var clear = Encoding.UTF8.GetBytes(plaintext);
        var cipher = new byte[clear.Length];
        var tag = new byte[TagBytes];
        using var aes = new AesGcm(Convert.FromBase64String(base64Key), TagBytes);
        aes.Encrypt(nonce, clear, cipher, tag);
        return [.. nonce, .. cipher, .. tag];
    }
}
