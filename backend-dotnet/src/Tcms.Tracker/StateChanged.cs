namespace Tcms.Tracker;

/// <summary>
/// The payload of a coalesced "this state moved" event, which carries nothing: its handler rebuilds from current facts, so a
/// repeated or late delivery costs a repeated statement rather than a wrong answer.
/// </summary>
internal sealed record StateChanged;
