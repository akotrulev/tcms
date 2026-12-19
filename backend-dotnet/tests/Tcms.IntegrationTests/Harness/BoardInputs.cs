using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Harness;

/// <summary>The board documents the board tests send, built over the project's own statuses (plan 030 Q2).</summary>
public static class BoardInputs
{
    /// <summary>A column claiming the statuses named, in that order; its default is the first of them.</summary>
    public static BoardColumnInput Column(
        string name, IReadOnlyList<IssueStatusRef> statuses, int? wipLimit, params string[] claimed)
    {
        ArgumentNullException.ThrowIfNull(claimed);
        var ids = claimed.Select(status => StatusId(statuses, status)).ToList();
        return new BoardColumnInput(ids[0], null, name, ids, wipLimit);
    }

    /// <summary>One column per status, <paramref name="limitedColumn"/> limited to <paramref name="limit"/>.</summary>
    public static BoardInput PerStatus(
        string name,
        SwimlaneBy swimlaneBy,
        IReadOnlyList<IssueStatusRef> statuses,
        string? limitedColumn = null,
        int? limit = null)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        return new BoardInput(
            statuses.Select(status => new BoardColumnInput(
                status.Id, null, status.Name, [status.Id], status.Name == limitedColumn ? limit : null)).ToList(),
            name,
            swimlaneBy);
    }

    /// <summary>The eleven statuses folded into three columns — the stakeholder board the seed deliberately does not make.</summary>
    public static BoardInput Coarse(
        IReadOnlyList<IssueStatusRef> statuses,
        string name = "Coarse",
        SwimlaneBy swimlaneBy = SwimlaneBy.NONE,
        int? inFlightLimit = null) =>
        new(
            [
                Column("Not started", statuses, null, "New", "Refining", "Ready to develop"),
                Column(
                    "In flight", statuses, inFlightLimit,
                    "In progress", "In review", "Ready for test", "In test", "Ready to deploy", "Rework", "Blocked"),
                Column("Done", statuses, null, "Done"),
            ],
            name,
            swimlaneBy);

    /// <summary>The stored columns as a write sends them back, each keeping its id.</summary>
    public static IReadOnlyList<BoardColumnInput> Kept(IEnumerable<BoardColumn> columns) =>
        columns.Select(column => new BoardColumnInput(
            column.DefaultStatusId, column.Id, column.Name, column.Statuses.Select(status => status.Id).ToList(), column.WipLimit)).ToList();

    public static Guid StatusId(IReadOnlyList<IssueStatusRef> statuses, string name)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        return statuses.Single(status => status.Name == name).Id;
    }
}
