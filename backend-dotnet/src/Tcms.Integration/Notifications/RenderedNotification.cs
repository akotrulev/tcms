using System.Text;

namespace Tcms.Integration.Notifications;

/// <summary>What a notice says, before any transport sees it.</summary>
internal sealed record RenderedNotification(string Title, string Summary, IReadOnlyList<NotificationFact> Facts)
{
    public string AsPlainText()
    {
        var text = new StringBuilder(Title).Append("\n\n").Append(Summary);
        foreach (var fact in Facts)
        {
            text.Append('\n').Append(fact.Label).Append(": ").Append(fact.Value);
        }

        return text.ToString();
    }
}
