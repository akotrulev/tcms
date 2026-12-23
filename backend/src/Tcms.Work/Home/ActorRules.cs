using Tcms.Http.Contract;

namespace Tcms.Work.Home;

/// <summary>Who one history row says acted: the user and the token, and what each is.</summary>
internal sealed record ChangeActor(Guid? UserId, Guid? TokenId, string? UserKind, string? TokenPurpose, Guid? TokenRoleId);

/// <summary>One operation on one issue.</summary>
internal sealed record IssueChange(Guid IssueId, DateTimeOffset At, ChangeActor Actor);

/// <summary>Who made a change, and what counts as one (spec 049 <c>## How a change is counted</c>). Pure.</summary>
/// <remarks>
/// The user kind, the token purpose and the two role ids are Identity's (<c>ApiTokenPurpose</c>, <c>Role</c>), written a
/// second time here: this module references no leaf module (plan 049 D6).
/// </remarks>
internal static class ActorRules
{
    private const string ServerAgentUserKind = "SERVER_AGENT";

    private const string InAppAssistantPurpose = "IN_APP_ASSISTANT";

    private static readonly Guid AgentRoleId = new("10000000-0000-4000-8000-000000000008");

    private static readonly Guid AutomationServiceRoleId = new("10000000-0000-4000-8000-000000000005");

    /// <summary>History rows of an issue that changed nothing: a refused close, a refused move and a merge left waiting.</summary>
    internal static readonly string[] NotChanges = ["issue.close_refused", "issue.move_refused", "issue.merge_waiting"];

    /// <summary>The first that applies, in the spec's order.</summary>
    /// <param name="actor">
    /// Null when the history holds no change to read, which says neither a pull request nor anything else: a person.
    /// </param>
    public static HomeActorKind KindOf(ChangeActor? actor) => actor switch
    {
        null => HomeActorKind.PERSON,
        { UserKind: ServerAgentUserKind } => HomeActorKind.SERVER_AGENT,
        { TokenPurpose: InAppAssistantPurpose } => HomeActorKind.ASSISTANT,
        _ when actor.TokenRoleId == AgentRoleId => HomeActorKind.ASSISTANT,
        _ when actor.TokenRoleId == AutomationServiceRoleId => HomeActorKind.CI,
        { UserId: null, TokenId: null } => HomeActorKind.PULL_REQUEST,
        _ => HomeActorKind.PERSON,
    };

    public static bool IsAi(HomeActorKind kind) => kind is HomeActorKind.SERVER_AGENT or HomeActorKind.ASSISTANT;

    /// <summary>
    /// The changes these rows make, in the rows' order: the rows of one issue with the same user and token at the same instant
    /// are one, and a row that changed nothing is none.
    /// </summary>
    /// <param name="rows">One row for each issue a history row names.</param>
    public static IReadOnlyList<IssueChange> Changes(IEnumerable<IssueAuditRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows
            .Where(row => !NotChanges.Contains(row.Action))
            .Select(row => new IssueChange(row.IssueId, row.OccurredAt, row.ToActor()))
            .DistinctBy(change => (change.IssueId, change.At, change.Actor.UserId, change.Actor.TokenId))
            .ToList();
    }

    /// <summary>
    /// The change that finished an issue: the one made at the instant its status began, else its newest. Null with no change.
    /// </summary>
    /// <param name="changes">The changes of one issue, in history order.</param>
    public static IssueChange? FinishOf(IEnumerable<IssueChange> changes, DateTimeOffset statusBegan)
    {
        ArgumentNullException.ThrowIfNull(changes);
        var ordered = changes.OrderBy(change => change.At).ToList();
        return ordered.LastOrDefault(change => change.At == statusBegan) ?? ordered.LastOrDefault();
    }
}
