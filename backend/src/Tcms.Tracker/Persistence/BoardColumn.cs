using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in BoardColumn.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One column of a board. Its position orders the columns left to right, and it is unique per board so two columns cannot claim one slot.
/// </summary>
public sealed partial class BoardColumn : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private BoardColumn()
    {
    }
#pragma warning restore CS8618

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid BoardId { get; private set; }

    public string Name { get; private set; }

    public int Position { get; private set; }

    /// <summary>
    /// NULL is no limit, and it is NOT zero: a zero limit would put the column permanently in breach, so its header would shout forever about a state nobody can leave.
    /// </summary>
    public int? WipLimit { get; private set; }

    /// <summary>
    /// The status a drop into this column MEANS. NOT NULL because a column whose default is unset is a column a drag cannot resolve, and choosing one of the claimed statuses at random is how a stakeholder board silently sets an issue to Blocked.
    /// </summary>
    public Guid DefaultStatusId { get; private set; }
}
