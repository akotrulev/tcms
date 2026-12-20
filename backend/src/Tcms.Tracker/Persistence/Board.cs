using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in Board.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// A LENS over a project&apos;s issues, never a container for them. No issue points at a board: an issue appears on every board whose columns claim its status, so dropping a board loses no work. Several boards over one project are the point — a team board and a stakeholder board are the same issues folded differently.
/// </summary>
public sealed partial class Board : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private Board()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid ProjectId { get; private set; }

    public string Name { get; private set; }

    /// <summary>
    /// The axis the board splits into lanes. RELEASE is deliberately absent until M3 adds the table behind it: a lane axis that is NULL for every issue renders one lane called None, which reads as a broken board rather than as an unbuilt feature.
    /// </summary>
    public string SwimlaneBy { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public Guid? CreatedBy { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public Guid? UpdatedBy { get; private set; }

    public long LockVersion { get; private set; }

    /// <summary>
    /// Left to right in the Work strip (021 D-f). A created board takes max + 1 and nothing reorders them yet. Deliberately not unique: two boards created in one instant may tie, and board.name breaks it — issue.rank&apos;s reasoning, one table over.
    /// </summary>
    public int Position { get; private set; }

    /// <summary>
    /// BUILDING lists non-epic issues; REFINEMENT lists issues whose type needs_refinement. Read-only through the API: a created board is BUILDING (plan 037 D13).
    /// </summary>
    public string Kind { get; private set; }
}
