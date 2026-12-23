using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Runbook.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// What a team runs to check one area of a project (plan 045): its notes and its tests, kept from release to release.
/// </summary>
public sealed partial class Runbook : ICompanyOwned
{
    private Runbook()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    /// <summary>
    /// The Area value the runbook is for, or NULL for the issues with no area.
    /// </summary>
    public Guid? AreaId { get; private set; }

    /// <summary>
    /// The runbook_revision that holds the current notes, or NULL when none were written.
    /// </summary>
    public Guid? NotesRevisionId { get; private set; }

    /// <summary>
    /// The number the next test takes. Numbers are never reused.
    /// </summary>
    public int NextTestNumber { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }
}
