using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in ReleaseFindingNote.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One remark on a finding (plan 046). A row is added, never edited.
/// </summary>
public sealed partial class ReleaseFindingNote : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private ReleaseFindingNote()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid FindingId { get; private set; }

    public string Body { get; private set; }

    /// <summary>
    /// A later run that saw the same thing again, or NULL.
    /// </summary>
    public Guid? RunId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    /// <summary>
    /// Written by an assistant or a script rather than in a signed-in session.
    /// </summary>
    public bool ByToken { get; private set; }
}
