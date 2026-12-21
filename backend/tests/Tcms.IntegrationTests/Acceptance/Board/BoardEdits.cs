using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>Edits of a board's save body, each returning a new <see cref="BoardInput"/> (plan 037 Q1).</summary>
public static class BoardEdits
{
    /// <summary>The body that saves <paramref name="board"/> as it stands, columns in position order.</summary>
    public static BoardInput AsInput(this Tcms.Http.Contract.Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        var columns = board.Columns
            .OrderBy(column => column.Position)
            .Select(column => new BoardColumnInput(
                column.DefaultStatusId, column.Id, column.Name, column.Statuses.Select(status => status.Id).ToList(), column.WipLimit))
            .ToList();
        return new BoardInput(columns, board.Name, board.SwimlaneBy);
    }

    public static BoardInput WithoutColumn(this BoardInput input, Guid columnId)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input with { Columns = input.Columns.Where(column => column.Id != columnId).ToList() };
    }

    public static BoardInput WithColumnNamed(this BoardInput input, Guid columnId, string name)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input with
        {
            Columns = input.Columns.Select(column => column.Id == columnId ? column with { Name = name } : column).ToList(),
        };
    }

    public static BoardInput WithWipLimit(this BoardInput input, Guid columnId, int? limit)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input with
        {
            Columns = input.Columns.Select(column => column.Id == columnId ? column with { WipLimit = limit } : column).ToList(),
        };
    }

    public static BoardInput WithSwimlanes(this BoardInput input, SwimlaneBy swimlaneBy)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input with { SwimlaneBy = swimlaneBy };
    }

    public static BoardInput Reordered(this BoardInput input, params Guid[] columnIds)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(columnIds);
        return input with { Columns = columnIds.Select(id => input.Columns.Single(column => column.Id == id)).ToList() };
    }
}
