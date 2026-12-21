using Tcms.Http.Contract;

namespace Tcms.Tracker.PullRequests;

/// <summary>
/// Linking a pull request to a demo card and marking a card as waiting for a merge, without GitHub. Public so the host's
/// <c>seed-demo-data</c> shows the screens real data (plan 033 D25, plan 038 B3); the rules of the delivery are not run, only its stored result is written.
/// </summary>
public interface IPullRequestSeed
{
    /// <summary>Links <paramref name="pull"/> to the issue; false when the issue is unknown or already lists that address.</summary>
    Task<bool> LinkAsync(string issueKey, SeededPullRequest pull, CancellationToken cancellationToken);

    /// <summary>Marks the issue as waiting for a person after a merge; false when it is unknown.</summary>
    Task<bool> WaitAsync(string issueKey, MergeWaitingReason reason, CancellationToken cancellationToken);
}

/// <summary>A demo pull request into the repository's default branch, from a branch of the repository itself.</summary>
public sealed record SeededPullRequest(string Repository, int Number, string Title, PullRequestState State, string AuthorLogin, bool Delivers);
