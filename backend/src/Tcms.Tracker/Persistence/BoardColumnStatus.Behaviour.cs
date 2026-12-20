namespace Tcms.Tracker.Persistence;

/// <summary>The writer of the Java <c>BoardColumnStatus</c>.</summary>
public sealed partial class BoardColumnStatus
{
    internal static BoardColumnStatus Claim(Guid companyId, Guid boardId, Guid columnId, Guid statusId) =>
        new() { CompanyId = companyId, BoardId = boardId, ColumnId = columnId, StatusId = statusId };
}
