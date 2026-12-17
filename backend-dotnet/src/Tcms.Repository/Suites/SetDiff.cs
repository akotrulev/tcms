namespace Tcms.Repository.Suites;

/// <summary>
/// What a reconcile of a keyed set changes: the stored members the new list no longer wants, and the wanted ones that are not
/// stored. Rows already present and still wanted are in neither, so <c>added_by</c>/<c>added_at</c> keep meaning "who first
/// added this" and not "who last saved the suite".
/// </summary>
internal sealed record SetDiff<T>(IReadOnlyList<T> Stale, IReadOnlyList<T> Added)
    where T : notnull
{
    public static SetDiff<T> Of(IEnumerable<T> stored, IReadOnlyList<T> wanted)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(wanted);
        var wantedSet = wanted.ToHashSet();
        var storedList = stored.ToList();
        var carried = storedList.Where(wantedSet.Contains).ToHashSet();
        return new SetDiff<T>(
            [.. storedList.Where(member => !wantedSet.Contains(member))],
            [.. wanted.Where(member => !carried.Contains(member))]);
    }
}
