using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in BoardColumnStatus.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// Which statuses a column claims. ~~Every status is claimed by exactly one column per board~~ and only half of that was expressible here → SUPERSEDED by 021 R7: a board claims a SUBSET, so &quot;at least one column per status&quot; is no longer a rule at all. What survives is uq_board_column_status — at most one column per status PER BOARD, which is what makes a card&apos;s column unambiguous and a drop resolvable. The protection the dropped half gave, that no card is invisible on every board, is a read now: getBoardCoverage reports a status no board claims. board_id is denormalised onto the row so the unique index can exist at all.
/// </summary>
public sealed partial class BoardColumnStatus : ICompanyOwned
{
    private BoardColumnStatus()
    {
    }

    public Guid CompanyId { get; private set; }

    public Guid BoardId { get; private set; }

    public Guid ColumnId { get; private set; }

    public Guid StatusId { get; private set; }
}
