using IssueView = Tcms.Http.Contract.Issue;

namespace Tcms.Tracker.Attachments;

/// <summary>What attaching drafts by id did.</summary>
internal abstract record DraftClaim
{
    private DraftClaim()
    {
    }

    /// <summary>The span's outcome.</summary>
    public string Name => GetType().Name.ToLowerInvariant();

    public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : DraftClaim;

    /// <summary>An id is not a draft of this caller in the issue's project; nothing was attached.</summary>
    public sealed record NotYourDraft : DraftClaim;

    public sealed record Attached(IssueView View) : DraftClaim;
}
