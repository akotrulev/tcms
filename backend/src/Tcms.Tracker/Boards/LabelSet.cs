namespace Tcms.Tracker.Boards;

/// <summary>
/// What replacing an issue's whole label set changes. A replacement rather than add and remove calls, so a stale client cannot
/// take off a label somebody else has just added without sending a set that says so.
/// </summary>
internal sealed record LabelSet(
    int Foreign, IReadOnlySet<Guid> Wanted, IReadOnlySet<Guid> Add, IReadOnlySet<Guid> Remove)
{
    /// <summary>
    /// <paramref name="submitted"/> over <paramref name="held"/>; an absent list is the empty set, as in the Java.
    /// <see cref="Foreign"/> counts the submitted ids that are not among the project's <paramref name="known"/> labels.
    /// </summary>
    public static LabelSet Replace(IEnumerable<Guid>? submitted, IEnumerable<Guid> known, IEnumerable<Guid> held)
    {
        var wanted = (submitted ?? []).ToHashSet();
        var carried = held.ToHashSet();
        return new LabelSet(
            wanted.Except(known).Count(),
            wanted,
            wanted.Except(carried).ToHashSet(),
            carried.Except(wanted).ToHashSet());
    }
}
