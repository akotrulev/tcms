using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssuePullRequest.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// A pull request as the last delivery described it, linked to one issue. NO FOREIGN KEY to github_connection: disconnecting a repository keeps what already happened.
/// </summary>
public sealed partial class IssuePullRequest : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private IssuePullRequest()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public Guid IssueId { get; private set; }

    public string Url { get; private set; }

    public string RepositoryName { get; private set; }

    public int Number { get; private set; }

    public string Title { get; private set; }

    public string BaseBranch { get; private set; }

    public string AuthorLogin { get; private set; }

    public string State { get; private set; }

    /// <summary>
    /// The pull request names this issue as the work it delivers, rather than only mentioning it.
    /// </summary>
    public bool Delivers { get; private set; }

    public bool IntoDefault { get; private set; }

    public bool FromFork { get; private set; }

    /// <summary>
    /// Merged while another delivering pull request of the issue was open; cleared on completing.
    /// </summary>
    public bool MergeHeld { get; private set; }

    /// <summary>
    /// GitHub&apos;s updated_at for the event that wrote this row: an older event is ignored.
    /// </summary>
    public DateTime GithubUpdatedAt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }
}
