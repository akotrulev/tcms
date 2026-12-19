using Tcms.Http.Contract;

namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>IssueStatus</c>. The table has no lock column: the workflow is replaced whole.</summary>
public sealed partial class IssueStatus
{
    internal static IssueStatus Create(
        Guid id, Guid companyId, Guid projectId, string name, IssueStatusKind kind, int position, bool blocking)
    {
        var created = new IssueStatus { Id = id, CompanyId = companyId, ProjectId = projectId };
        created.Redefine(name, kind, position, blocking);
        return created;
    }

    internal void Redefine(string name, IssueStatusKind kind, int position, bool blocking)
    {
        Name = name;
        Kind = kind.ToString();
        Position = position;
        Blocking = blocking;
    }

    /// <summary>
    /// Run and saved for every status before any flag is set: <c>uq_issue_status_one_blocking</c> is not deferred, so moving the
    /// flag from one status to another in one statement order would be refused.
    /// </summary>
    internal void ClearBlocking() => Blocking = false;
}
