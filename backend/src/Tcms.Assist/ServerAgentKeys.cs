using Microsoft.Extensions.Options;
using Tcms.Assist.Persistence;
using Tcms.Tenancy;

namespace Tcms.Assist;

/// <summary>Seals and opens server agents' model keys under <c>Tcms:Assist:SecretKey</c>. Read only while AI is on.</summary>
internal sealed class ServerAgentKeys(IOptions<AssistOptions> options)
{
    private const int HintLength = 4;

    private SecretCipher Cipher => new(
        options.Value.SecretKey ?? throw new InvalidOperationException("Tcms:Assist:SecretKey is not set, so no key can be sealed."));

    public SealedKey Seal(string apiKey)
    {
        ArgumentNullException.ThrowIfNull(apiKey);
        return new SealedKey(Cipher.Encrypt(apiKey), apiKey[^Math.Min(HintLength, apiKey.Length)..]);
    }

    public string Open(byte[] stored) => Cipher.Decrypt(stored);
}
