using DocPageView = Tcms.Http.Contract.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>What a page write came to — the Java <c>DocPageWriteService.Outcome</c>. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record DocPageWrite
{
    private DocPageWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : DocPageWrite;

    internal sealed record Forbidden : DocPageWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DocPageWrite;

    /// <summary>Somebody else saved first: the <c>If-Match</c> sent, or the row read, is no longer the stored version.</summary>
    internal sealed record Stale : DocPageWrite;

    /// <summary>The write would orphan child pages, or delete content something links to.</summary>
    internal sealed record WouldBreak(int ChildPages, long Links) : DocPageWrite;

    internal sealed record Created(DocPageView View) : DocPageWrite;

    /// <summary>The key had already made a page: that page, and nothing was written.</summary>
    internal sealed record Replayed(DocPageView View) : DocPageWrite;

    internal sealed record Updated(DocPageView View) : DocPageWrite;

    internal sealed record Deleted : DocPageWrite;
}
