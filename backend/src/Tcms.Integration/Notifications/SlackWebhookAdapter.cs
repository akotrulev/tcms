using System.Text.Json.Nodes;
using Tcms.Http.Contract;

namespace Tcms.Integration.Notifications;

/// <summary>Slack's Block Kit. <c>text</c> beside the blocks is what a phone's lock screen shows.</summary>
internal sealed class SlackWebhookAdapter(WebhookPoster poster) : INotificationChannelPort
{
    private const int MaxFields = 10;

    public NotificationChannelKind Kind => NotificationChannelKind.SLACK;

    public Task DeliverAsync(RenderedNotification notification, ChannelConfig config, CancellationToken cancellationToken) =>
        poster.PostAsync(config.WebhookUrl!, Body(notification), cancellationToken);

    internal static string Body(RenderedNotification notification)
    {
        var blocks = new JsonArray(
            new JsonObject { ["type"] = "header", ["text"] = Text("plain_text", notification.Title) },
            new JsonObject { ["type"] = "section", ["text"] = Text("mrkdwn", notification.Summary) });
        if (notification.Facts.Count > 0)
        {
            var fields = notification.Facts.Take(MaxFields)
                .Select(fact => (JsonNode)Text("mrkdwn", $"*{fact.Label}*\n{fact.Value}"))
                .ToArray();
            blocks.Add((JsonNode)new JsonObject { ["type"] = "section", ["fields"] = new JsonArray(fields) });
        }

        return new JsonObject { ["text"] = notification.Title, ["blocks"] = blocks }.ToJsonString();
    }

    private static JsonObject Text(string type, string text) => new() { ["type"] = type, ["text"] = text };
}
