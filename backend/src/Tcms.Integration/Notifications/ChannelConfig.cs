using Tcms.Tenancy;
using System.Text.Json;
using Tcms.Http.Contract;
using ChannelRow = Tcms.Integration.Persistence.NotificationChannel;

namespace Tcms.Integration.Notifications;

/// <summary>
/// What an adapter needs to deliver: the decrypted webhook, or the recipients — the Java <c>ChannelConfig</c>. It lives for one
/// delivery. <see cref="ToString"/> names the kind only, because the webhook is the credential.
/// </summary>
internal sealed record ChannelConfig(NotificationChannelKind Kind, string? WebhookUrl, IReadOnlyList<string> Recipients)
{
    private const string RecipientsMember = "recipients";

    /// <exception cref="InvalidOperationException">The channel is not configured for its kind, or its secret does not open.</exception>
    public static ChannelConfig Of(ChannelRow channel, SecretCipher cipher)
    {
        var kind = Enum.Parse<NotificationChannelKind>(channel.Kind);
        if (kind == NotificationChannelKind.EMAIL)
        {
            var recipients = RecipientsOf(channel.Config);
            return recipients.Count > 0
                ? new(kind, null, recipients)
                : throw new InvalidOperationException($"Channel '{channel.Name}' is an email channel with no recipients configured");
        }

        return channel.Secret is { } secret
            ? new(kind, cipher.Decrypt(secret), [])
            : throw new InvalidOperationException($"Channel '{channel.Name}' is a {channel.Kind} webhook with no URL configured");
    }

    /// <summary>The addresses in a channel's <c>config</c> document, trimmed, blanks dropped.</summary>
    public static IReadOnlyList<string> RecipientsOf(string config)
    {
        using var document = JsonDocument.Parse(config);
        return document.RootElement.TryGetProperty(RecipientsMember, out var listed) && listed.ValueKind == JsonValueKind.Array
            ? listed.EnumerateArray()
                .Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString()!.Trim() : string.Empty)
                .Where(address => address.Length > 0)
                .ToList()
            : [];
    }

    public static string Document(IReadOnlyList<string> recipients) =>
        JsonSerializer.Serialize(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [RecipientsMember] = recipients });

    public override string ToString() => $"ChannelConfig {Kind}";
}
