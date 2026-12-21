using Tcms.Http.Contract;

namespace Tcms.Tracker.PullRequests;

/// <summary>
/// The <c>integration.pull_request_changed</c> payload (plan 038 §2) as <c>Tcms.Tracker</c> reads it: each module declares its own record of an
/// event. The wire names are pinned by <c>Tcms.Integration.UnitTests</c>' <c>PullRequestChangedTests</c>. <see cref="State"/> is the contract's
/// <see cref="PullRequestState"/> written by name; <see cref="References"/> is empty for an edit that took every key out.
/// </summary>
internal sealed record PullRequestChanged(
    Guid ProjectId,
    Guid RepositoryId,
    string Repository,
    int Number,
    string Url,
    string Title,
    string BaseBranch,
    bool IntoDefaultBranch,
    bool FromFork,
    string AuthorLogin,
    PullRequestState State,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<NamedIssue> References);

/// <summary>An issue key of the connected project that a pull request names, and whether it delivers the issue or only mentions it.</summary>
internal sealed record NamedIssue(string IssueKey, bool Delivers);
