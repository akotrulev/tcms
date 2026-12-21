using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>
/// The writers of a pull request's link to an issue. A link keeps what the last delivery said, and no foreign key reaches the
/// connection, so disconnecting a repository leaves what happened (plan 038 D9).
/// </summary>
public sealed partial class IssuePullRequest
{
    internal static IssuePullRequest Linked(
        Guid id,
        Guid companyId,
        Guid projectId,
        Guid issueId,
        string url,
        string repositoryName,
        int number,
        string title,
        string baseBranch,
        string authorLogin,
        PullRequestState state,
        bool delivers,
        bool intoDefault,
        bool fromFork,
        DateTimeOffset githubUpdatedAt,
        DateTimeOffset now)
    {
        var link = new IssuePullRequest
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IssueId = issueId,
            Url = url,
            RepositoryName = repositoryName,
            Number = number,
            CreatedAt = now.UtcDateTime,
        };
        link.Record(title, baseBranch, authorLogin, state, delivers, intoDefault, fromFork, githubUpdatedAt, now);
        return link;
    }

    /// <summary>What the delivery that wrote this row said. The caller has already ignored an event older than <see cref="GithubUpdatedAt"/>.</summary>
    internal void Record(
        string title,
        string baseBranch,
        string authorLogin,
        PullRequestState state,
        bool delivers,
        bool intoDefault,
        bool fromFork,
        DateTimeOffset githubUpdatedAt,
        DateTimeOffset now)
    {
        Title = title;
        BaseBranch = baseBranch;
        AuthorLogin = authorLogin;
        State = state.ToString();
        Delivers = delivers;
        IntoDefault = intoDefault;
        FromFork = fromFork;
        GithubUpdatedAt = githubUpdatedAt.UtcDateTime;
        UpdatedAt = now.UtcDateTime;
    }

    /// <summary>The merge waited for another delivering pull request of the issue.</summary>
    internal void Hold(DateTimeOffset now)
    {
        MergeHeld = true;
        UpdatedAt = now.UtcDateTime;
    }

    /// <summary>The issue was finished, so this merge has had its effect.</summary>
    internal void ReleaseHold(DateTimeOffset now)
    {
        MergeHeld = false;
        UpdatedAt = now.UtcDateTime;
    }
}
