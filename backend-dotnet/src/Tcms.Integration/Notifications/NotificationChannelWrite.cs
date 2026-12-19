using View = Tcms.Http.Contract.NotificationChannel;

namespace Tcms.Integration.Notifications;

/// <summary>What a channel write answered — the Java <c>NotificationChannelService.Outcome</c>.</summary>
internal abstract record NotificationChannelWrite
{
    private NotificationChannelWrite()
    {
    }

    internal sealed record NotFound : NotificationChannelWrite;

    internal sealed record Forbidden : NotificationChannelWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : NotificationChannelWrite;

    internal sealed record Conflict : NotificationChannelWrite;

    internal sealed record Saved(View View, bool Created) : NotificationChannelWrite;

    internal sealed record Deleted : NotificationChannelWrite;
}
