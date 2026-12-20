namespace Tcms.Integration.Notifications;

/// <summary>A channel one occurrence is to be told to. The kind is the stored one (<c>SLACK</c>, <c>TEAMS</c>, <c>EMAIL</c>).</summary>
internal sealed record SubscribedChannel(Guid Id, string Name, string Kind);
