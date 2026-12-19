namespace Tcms.Documentation.Links;

/// <summary>What a link write came to. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record LinkOutcome
{
    /// <summary>Whether a row was created, removed or changed: what the written-links counter counts.</summary>
    public virtual bool Wrote => false;

    public string Name => GetType().Name.ToLowerInvariant();
}
