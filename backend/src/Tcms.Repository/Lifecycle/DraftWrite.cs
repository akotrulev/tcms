namespace Tcms.Repository.Lifecycle;

/// <summary>What one of the three draft verbs did (the Java <c>CaseDraftService.Outcome</c>).</summary>
internal abstract record DraftWrite
{
    private DraftWrite()
    {
    }

    /// <summary>Unreachable project, a case that is not in it, or a soft-deleted case: one bodiless 404.</summary>
    public sealed record NotFound : DraftWrite;

    /// <summary>Reachable, and <c>project:contribute</c> is not held.</summary>
    public sealed record Forbidden : DraftWrite;

    /// <summary>A malformed autosave: a missing <c>lockVersion</c>, or content over the ceiling.</summary>
    public sealed record Invalid(string Field, string Message) : DraftWrite;

    /// <summary>The case is readable and has no buffered draft: an ordinary state, not a missing resource.</summary>
    public sealed record Empty : DraftWrite;

    public sealed record Found(CaseDraftView Draft) : DraftWrite;

    /// <summary>The buffer is gone, or was never there, which answers the same.</summary>
    public sealed record Discarded : DraftWrite;
}
