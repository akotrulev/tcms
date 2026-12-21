using Tcms.Http.Contract;

namespace Tcms.Integration.GitHub;

/// <summary>
/// The <c>integration.pull_request_changed</c> payload (plan 038 §2): what a signed delivery said about one pull request, read for
/// <c>Tcms.Tracker</c>, which declares its own record of the same members. <see cref="State"/> is the contract's <see cref="PullRequestState"/>, written by name.
/// No description travels: it is read for keys and dropped. Wire names are pinned by <c>PullRequestChangedTests</c>.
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
    IReadOnlyList<PullRequestReference> References);
