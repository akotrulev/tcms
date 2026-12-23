using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in RunbookTest.Behaviour.cs.
namespace Tcms.Tracker.Persistence;

/// <summary>
/// One check script of a runbook (plan 045). Not a test case. Retired rather than deleted.
/// </summary>
public sealed partial class RunbookTest : ICompanyOwned
{
    private RunbookTest()
    {
    }

    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid RunbookId { get; private set; }

    /// <summary>
    /// The n of the key T&lt;n&gt;, unique in its runbook.
    /// </summary>
    public int Number { get; private set; }

    /// <summary>
    /// The runbook_revision that holds the current text.
    /// </summary>
    public Guid RevisionId { get; private set; }

    /// <summary>
    /// The stack whose releases it runs for, or NULL for all of them.
    /// </summary>
    public Guid? StackId { get; private set; }

    /// <summary>
    /// A core flow, run at each cut whether or not an issue touched it.
    /// </summary>
    public bool EveryRun { get; private set; }

    /// <summary>
    /// When it stopped being run, or NULL while it is live.
    /// </summary>
    public DateTime? RetiredAt { get; private set; }
}
