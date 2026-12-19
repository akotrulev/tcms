using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in IssueWatcher.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Who is following an issue (story H8). An author is added here when they comment, so a person who has said something is following it by default rather than having to also press a star.
/// </summary>
public sealed partial class IssueWatcher : ICompanyOwned
{
    private IssueWatcher()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid IssueId { get; private set; }

    public Guid UserId { get; private set; }

    public DateTime CreatedAt { get; private set; }
}
