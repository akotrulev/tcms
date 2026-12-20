using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>Board</c>.</summary>
public sealed partial class Board
{
    internal static Board Create(
        Guid id, Guid companyId, Guid projectId, string name, SwimlaneBy swimlaneBy, int position) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Name = name,
            SwimlaneBy = swimlaneBy.ToString(),
            Kind = BoardKind.BUILDING.ToString(),
            Position = position,
        };

    /// <summary>
    /// The version moves even when the name and lane axis do not: the columns are rewritten with them, and two writers of
    /// one board must collide on this row before either touches a column.
    /// </summary>
    internal void Redefine(string name, SwimlaneBy swimlaneBy)
    {
        Name = name;
        SwimlaneBy = swimlaneBy.ToString();
        LockVersion++;
    }
}
