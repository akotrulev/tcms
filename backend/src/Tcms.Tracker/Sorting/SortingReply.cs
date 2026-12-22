namespace Tcms.Tracker.Sorting;

/// <summary>What a sorting or area-proposal call came to.</summary>
internal abstract record SortingReply<T>
{
    private SortingReply()
    {
    }

    public sealed record Ok(T Value) : SortingReply<T>;

    public sealed record NotFound : SortingReply<T>;

    public sealed record Forbidden : SortingReply<T>;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : SortingReply<T>;
}
