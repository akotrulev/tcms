using System.Security.Cryptography;
using System.Text;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>What GitHub puts in <c>X-Hub-Signature-256</c>: <c>sha256=</c> and the lower-case hex HMAC-SHA256 of the raw body under the secret as shown.</summary>
public static class DeliverySignature
{
    public static string Of(string secret, string body) => Of(secret, Encoding.UTF8.GetBytes(body));

    public static string Of(string secret, byte[] body) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body));
}

/// <summary>A delivery whose signature is wrong in the way TC-PRS-093 names: the body sent, the signature header (null for none) and any other header.</summary>
public sealed record DefectiveDelivery(string Body, string? Signature, (string Name, string Value)[] Headers);

/// <summary>The ways TC-PRS-093 names to get the signature wrong, each as a sender would write it.</summary>
public static class SignatureDefects
{
    public const string NotJson = "this is not json";

    public static DefectiveDelivery Of(string defect, string secret, string body) => defect switch
    {
        "another secret" => Signed(DeliverySignature.Of("0000000000000000000000000000000000000000000000000000000000000000", body), body),
        "altered body" => Signed(DeliverySignature.Of(secret, body + " "), body),
        "no prefix" => Signed(DeliverySignature.Of(secret, body)["sha256=".Length..], body),
        "non-hex" => Signed("sha256=" + new string('z', 64), body),
        "too short" => Signed(DeliverySignature.Of(secret, body)[..^2], body),
        "too long" => Signed(DeliverySignature.Of(secret, body) + "00", body),
        "upper case" => Signed("sha256=" + DeliverySignature.Of(secret, body)["sha256=".Length..].ToUpperInvariant(), body),
        "legacy sha1 only" => new DefectiveDelivery(body, null, [("X-Hub-Signature", "sha1=" + new string('0', 40))]),
        "not json, wrongly signed" => Signed(DeliverySignature.Of("0000000000000000000000000000000000000000000000000000000000000000", NotJson), NotJson),
        _ => throw new ArgumentOutOfRangeException(nameof(defect), defect, "No such signature defect."),
    };

    private static DefectiveDelivery Signed(string signature, string body) => new(body, signature, []);
}

/// <summary>Addresses no connection holds.</summary>
public static class UnknownHooks
{
    public static string Path(string kind) => kind switch
    {
        "a random GUID" => $"/api/v1/hooks/github/{new Tcms.Http.UuidV7IdGenerator(TimeProvider.System).NewId():D}",
        "not a GUID" => "/api/v1/hooks/github/not-a-guid",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No such unknown address."),
    };
}

/// <summary>How many bytes of entropy a secret as shown carries, whether the product shows it as hex, base64 or base64url (test plan OQ2).</summary>
public static class SecretEntropy
{
    public static int BytesOf(string secret)
    {
        if (secret.Length % 2 == 0 && secret.All(Uri.IsHexDigit))
        {
            return secret.Length / 2;
        }

        var standard = secret.Replace('-', '+').Replace('_', '/');
        var padded = standard.PadRight(standard.Length + ((4 - (standard.Length % 4)) % 4), '=');
        return Convert.FromBase64String(padded).Length;
    }
}
