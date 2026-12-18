using EvidenceView = Tcms.Http.Contract.Evidence;

namespace Tcms.Execution.Attachments;

/// <summary>What a write of evidence came to — the Java <c>EvidenceService.Outcome</c>. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
internal abstract record EvidenceWrite
{
    private EvidenceWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : EvidenceWrite;

    internal sealed record Forbidden : EvidenceWrite;

    /// <summary>The permission is held only over evidence the caller attached, and this is not theirs.</summary>
    internal sealed record NotTheAuthor : EvidenceWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : EvidenceWrite;

    internal sealed record RunClosed : EvidenceWrite;

    internal sealed record Attached(EvidenceView View) : EvidenceWrite;

    internal sealed record Deleted : EvidenceWrite;
}
