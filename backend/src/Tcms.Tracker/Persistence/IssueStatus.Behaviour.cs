using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>IssueStatus</c>. The table has no lock column: the workflow is replaced whole.</summary>
public sealed partial class IssueStatus
{
    internal static IssueStatus Create(
        Guid id, Guid companyId, Guid projectId, string name, IssueStatusKind kind, int position)
    {
        var created = new IssueStatus { Id = id, CompanyId = companyId, ProjectId = projectId };
        created.Redefine(name, kind, position);
        return created;
    }

    internal void Redefine(string name, IssueStatusKind kind, int position)
    {
        Name = name;
        Kind = kind.ToString();
        Position = position;
    }
}
