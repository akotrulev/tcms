using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// The edits plan 037's tests make to a served workflow before sending the whole document back, by status id, never by name: a Manager
/// renames a status that holds a role, drops a move, omits a status or tries to change a role.
/// </summary>
public static class BoardWorkflowEdits
{
    public static ProjectWorkflow WithoutStatusId(this ProjectWorkflow workflow, Guid statusId)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = workflow.Statuses.Where(status => status.Id != statusId).ToList() };
    }

    public static ProjectWorkflow WithoutMove(this ProjectWorkflow workflow, Guid from, Guid to)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with
        {
            Transitions = workflow.Transitions.Where(move => !(move.FromStatusId == from && move.ToStatusId == to)).ToList(),
        };
    }

    public static ProjectWorkflow WithStatusNamed(this ProjectWorkflow workflow, Guid statusId, string name)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = workflow.Statuses.Select(status => status.Id == statusId ? status with { Name = name } : status).ToList() };
    }

    public static ProjectWorkflow WithRole(this ProjectWorkflow workflow, Guid statusId, IssueStatusRole? role)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        return workflow with { Statuses = workflow.Statuses.Select(status => status.Id == statusId ? status with { Role = role } : status).ToList() };
    }

    /// <summary>
    /// The document as a settings screen sends it, member by member, so a status it has just added can leave out its <c>id</c>: every
    /// served status, type and move, then <paramref name="added"/> statuses and <paramref name="addedMoves"/>.
    /// </summary>
    public static CaseBody AsBody(
        this ProjectWorkflow workflow, IReadOnlyList<CaseBody> added, IReadOnlyList<(Guid From, Guid To)> addedMoves)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(added);
        ArgumentNullException.ThrowIfNull(addedMoves);
        var statuses = workflow.Statuses
            .Select(status => new CaseBody()
                .With("id", status.Id)
                .With("name", status.Name)
                .With("kind", status.Kind.ToString())
                .With("role", status.Role?.ToString()))
            .Concat(added)
            .ToList();
        var types = workflow.Types
            .Select(type => new CaseBody()
                .With("id", type.Id)
                .With("name", type.Name)
                .With("level", type.Level.ToString())
                .With("countsTowardCompletion", type.CountsTowardCompletion))
            .ToList();
        var moves = workflow.Transitions
            .Select(move => (move.FromStatusId, move.ToStatusId))
            .Concat(addedMoves.Select(move => (move.From, move.To)))
            .Select(move => new CaseBody().With("fromStatusId", move.Item1).With("toStatusId", move.Item2))
            .ToList();
        return new CaseBody().With("statuses", statuses).With("types", types).With("transitions", moves);
    }

    /// <summary>A status the Manager adds: no id, no role.</summary>
    public static CaseBody NewStatus(string name, IssueStatusKind kind) =>
        new CaseBody().With("id", null).With("name", name).With("kind", kind.ToString()).With("role", null);
}
