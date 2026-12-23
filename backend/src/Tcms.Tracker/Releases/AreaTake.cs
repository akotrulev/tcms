namespace Tcms.Tracker.Releases;

/// <summary>What taking a part for a run came to (plan 045).</summary>
internal abstract record AreaTake
{
    private AreaTake()
    {
    }

    /// <summary>The caller owns it and its testing has started, once the caller saves.</summary>
    public sealed record Taken : AreaTake;

    /// <summary>Somebody else's.</summary>
    public sealed record Owned(Guid OwnerId) : AreaTake;

    /// <summary>The release does not have the part, or the area has no issues in it.</summary>
    public sealed record Unknown : AreaTake;
}
