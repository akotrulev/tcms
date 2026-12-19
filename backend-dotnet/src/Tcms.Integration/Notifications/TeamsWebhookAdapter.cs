using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Integration.Notifications;

/// <summary>Teams' MessageCard. Teams refuses a card with no <c>summary</c>.</summary>
internal sealed class TeamsWebhookAdapter(WebhookPoster poster) : INotificationChannelPort
{
    public NotificationChannelKind Kind => NotificationChannelKind.TEAMS;

    public Task DeliverAsync(RenderedNotification notification, ChannelConfig config, CancellationToken cancellationToken) =>
        poster.PostAsync(config.WebhookUrl!, Body(notification), cancellationToken);

    internal static string Body(RenderedNotification notification)
    {
        var facts = notification.Facts
            .Select(fact => (JsonNode)new JsonObject { ["name"] = fact.Label, ["value"] = fact.Value })
            .ToArray();
        return new JsonObject
        {
            ["@type"] = "MessageCard",
            ["@context"] = "https://schema.org/extensions",
            ["summary"] = notification.Title,
            ["title"] = notification.Title,
            ["text"] = notification.Summary,
            ["sections"] = new JsonArray(new JsonObject { ["facts"] = new JsonArray(facts) }),
        }.ToJsonString();
    }
}
