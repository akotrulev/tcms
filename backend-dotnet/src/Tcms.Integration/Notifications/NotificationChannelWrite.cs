using View = Tcms.Http.Contract.NotificationChannel;

namespace Tcms.Integration.Notifications;

/// <summary>What a channel write answered — the Java <c>NotificationChannelService.Outcome</c>.</summary>
public abstract record NotificationChannelWrite
{
    private NotificationChannelWrite()
    {
    }

    public sealed record NotFound : NotificationChannelWrite;

    public sealed record Forbidden : NotificationChannelWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : NotificationChannelWrite;

    public sealed record Conflict : NotificationChannelWrite;

    public sealed record Saved(View View, bool Created) : NotificationChannelWrite;

    public sealed record Deleted : NotificationChannelWrite;
}
