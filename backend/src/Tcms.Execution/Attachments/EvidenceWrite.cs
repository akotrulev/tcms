using EvidenceView = Tcms.Http.Contract.Evidence;

namespace Tcms.Execution.Attachments;

/// <summary>What a write of evidence came to — the Java <c>EvidenceService.Outcome</c>. <see cref="Name"/> is the span's <c>outcome</c>.</summary>
public abstract record EvidenceWrite
{
    private EvidenceWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record NotFound : EvidenceWrite;

    public sealed record Forbidden : EvidenceWrite;

    /// <summary>The permission is held only over evidence the caller attached, and this is not theirs.</summary>
    public sealed record NotTheAuthor : EvidenceWrite;

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : EvidenceWrite;

    public sealed record RunClosed : EvidenceWrite;

    public sealed record Attached(EvidenceView View) : EvidenceWrite;

    public sealed record Deleted : EvidenceWrite;
}
