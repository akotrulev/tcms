using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using IdentityRole = Tcms.Identity.Persistence.Role;

namespace Tcms.Tracker.Releases.Changes;

/// <summary>One <c>audit_event</c> row of one issue that may say something about a release, with what its actor is.</summary>
/// <param name="ReleaseId">The release the row's <c>releaseId</c> names, or null.</param>
/// <param name="PreviousReleaseId">The release the row's <c>previousReleaseId</c> names, or null.</param>
/// <param name="Included">An automated move's <c>included</c>, or null.</param>
/// <param name="FromDone">An automated move left a status of kind <c>DONE</c>.</param>
/// <param name="AlreadyTargeted">The issue's last earlier row naming the release put it there.</param>
internal sealed record AuditChange(
    Guid IssueId,
    string IssueKey,
    long KeySeq,
    string Title,
    string Action,
    DateTime At,
    Guid? ReleaseId,
    Guid? PreviousReleaseId,
    bool? Included,
    bool FromDone,
    bool AlreadyTargeted,
    Guid? UserId,
    Guid? TokenId,
    string? UserKind,
    string? TokenPurpose,
    Guid? TokenRoleId);

/// <summary>Which changes of a release an issue's history rows say, and who made a change (plan 051 spec). Pure.</summary>
internal static class ChangeRules
{
    /// <summary>The action of a move by a pull request, which alone carries its release placement in the row.</summary>
    public const string Moved = "issue.moved";

    public const string Blocked = "issue.blocked";

    public const string Unblocked = "issue.unblocked";

    public const string Targeted = "issue.release_targeted";

    public const string HeldBack = "issue.release_held_back";

    public const string CarriedOver = "issue.carried_over";

    public const string Left = "issue.release_left";

    public const string Included = "issue.release_included";

    public const string Excluded = "issue.release_excluded";

    private const string ServerAgentUserKind = "SERVER_AGENT";

    /// <summary>
    /// The changes these rows make to the release, each with the row that says it. Added, built and removed are of any issue;
    /// blocked and unblocked only of a counted one. A retarget that also takes the work out writes
    /// <c>release_excluded</c> against the release it goes to, so that row beside an arrival is no removal.
    /// </summary>
    public static IReadOnlyList<(ReleaseChangeKind Kind, AuditChange Row)> IssueChanges(
        IReadOnlyCollection<AuditChange> rows, Guid releaseId, IReadOnlySet<Guid> counted)
    {
        var arrivals = rows
            .Where(row => IsTargeting(row.Action) && row.ReleaseId == releaseId)
            .Select(row => (row.IssueId, row.At))
            .ToHashSet();
        return rows
            .SelectMany(row => KindsOf(row, releaseId, counted.Contains(row.IssueId), arrivals.Contains((row.IssueId, row.At)))
                .Select(kind => (kind, row)))
            .ToList();
    }

    /// <summary>
    /// Who an audit row or a result says acted, in the order of Work's <c>ActorRules</c>, which this module may not reference.
    /// </summary>
    /// <param name="noActor">What neither a user nor a token is: a pull request in the history, a person for a result.</param>
    public static HomeActorKind ActorKindOf(
        Guid? userId, Guid? tokenId, string? userKind, string? tokenPurpose, Guid? tokenRoleId, HomeActorKind noActor)
    {
        if (userKind == ServerAgentUserKind)
        {
            return HomeActorKind.SERVER_AGENT;
        }

        if (tokenPurpose == ApiTokenPurpose.InAppAssistant || tokenRoleId == IdentityRole.AgentId)
        {
            return HomeActorKind.ASSISTANT;
        }

        if (tokenRoleId == IdentityRole.AutomationServiceId)
        {
            return HomeActorKind.CI;
        }

        return userId is null && tokenId is null ? noActor : HomeActorKind.PERSON;
    }

    private static bool IsTargeting(string action) => action is Targeted or HeldBack or CarriedOver;

    private static IEnumerable<ReleaseChangeKind> KindsOf(
        AuditChange row, Guid releaseId, bool counted, bool arrivesAtThatInstant)
    {
        var here = row.ReleaseId == releaseId;
        switch (row.Action)
        {
            case Targeted or HeldBack or CarriedOver when here:
                yield return ReleaseChangeKind.ISSUE_ADDED;
                break;
            case Targeted or HeldBack or CarriedOver or Left when row.PreviousReleaseId == releaseId:
                yield return ReleaseChangeKind.ISSUE_REMOVED;
                break;
            case Included when here:
                yield return ReleaseChangeKind.ISSUE_BUILT;
                break;
            case Excluded when here && !arrivesAtThatInstant:
                yield return ReleaseChangeKind.ISSUE_REMOVED;
                break;
            case Blocked when counted:
                yield return ReleaseChangeKind.ISSUE_BLOCKED;
                break;
            case Unblocked when counted:
                yield return ReleaseChangeKind.ISSUE_UNBLOCKED;
                break;
            case Moved when here && row.Included == true && !row.FromDone:
                if (!row.AlreadyTargeted)
                {
                    yield return ReleaseChangeKind.ISSUE_ADDED;
                }

                yield return ReleaseChangeKind.ISSUE_BUILT;
                break;
            case Moved when here && row.Included == false && row.FromDone:
                yield return ReleaseChangeKind.ISSUE_REMOVED;
                break;
        }
    }
}
