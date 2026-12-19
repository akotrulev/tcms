using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>What a page write came to — the Java <c>DocPageWriteService.Outcome</c>. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
public abstract record DocPageWrite
{
    private DocPageWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : DocPageWrite;

    public sealed record Forbidden : DocPageWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DocPageWrite;

    /// <summary>Somebody else saved first: the <c>If-Match</c> sent, or the row read, is no longer the stored version.</summary>
    public sealed record Stale : DocPageWrite;

    /// <summary>The write would orphan child pages, or delete content something links to.</summary>
    public sealed record WouldBreak(int ChildPages, long Links) : DocPageWrite;

    public sealed record Created(DocPageView View) : DocPageWrite;

    /// <summary>The key had already made a page: that page, and nothing was written.</summary>
    public sealed record Replayed(DocPageView View) : DocPageWrite;

    public sealed record Updated(DocPageView View) : DocPageWrite;

    public sealed record Deleted : DocPageWrite;
}
