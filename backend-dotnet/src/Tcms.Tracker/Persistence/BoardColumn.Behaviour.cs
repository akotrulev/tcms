namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>BoardColumn</c>.</summary>
public sealed partial class BoardColumn
{
    internal static BoardColumn Create(
        Guid id, Guid companyId, Guid boardId, string name, int position, int? wipLimit, Guid defaultStatusId)
    {
        var created = new BoardColumn { Id = id, CompanyId = companyId, BoardId = boardId };
        created.Redefine(name, position, wipLimit, defaultStatusId);
        return created;
    }

    internal void Redefine(string name, int position, int? wipLimit, Guid defaultStatusId)
    {
        Name = name;
        Position = position;
        WipLimit = wipLimit;
        DefaultStatusId = defaultStatusId;
    }

    /// <summary>
    /// Out of the way of a reorder: <c>uq_board_column_position</c> is not deferrable, so every kept column is saved at a
    /// negative position before any takes its new one.
    /// </summary>
    internal void Park(int position) => Position = position;
}
