using Tcms.Tenancy;

// Scaffolded by tools/scaffold.sh from the migrated schema (plan 025 D16). Do not edit: change the
// template in tools/Tcms.Scaffold/CodeTemplates/EFCore/ and re-run. Behaviour goes in TestStep.Behaviour.cs.
namespace Tcms.Repository.Persistence;

public sealed partial class TestStep : ICompanyOwned
{
#pragma warning disable CS8618 // EF materializes every column; the behaviour partial's factories set them all.
    private TestStep()
    {
    }
#pragma warning restore CS8618

    /// <summary>
    /// STABLE. step_result FKs here, so inserting or reordering steps never reassigns evidence (plan §6m).
    /// </summary>
    public Guid Id { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid CaseId { get; private set; }

    public int Position { get; private set; }

    /// <summary>
    /// Non-null identifies a Gherkin step. One table serves both formats — splitting would double every query that does not care about format.
    /// </summary>
    public string? Keyword { get; private set; }

    public string Action { get; private set; }

    public string? TestData { get; private set; }

    public string? ExpectedResult { get; private set; }

    /// <summary>
    /// Gherkin&apos;s &quot;&quot;&quot; block argument — a multi-line string hanging off ONE step. Declared in V1 and first written in §255, which is also when it first had a contract field (TestStep.docString) to be served on. Before that it was a column nothing could fill: a .feature file with a doc string could not round-trip through this product.
    /// </summary>
    public string? Docstring { get; private set; }

    /// <summary>
    /// Gherkin&apos;s |-table argument as a JSON array of arrays of strings — [[&quot;name&quot;,&quot;qty&quot;],[&quot;widget&quot;,&quot;2&quot;]]. Rows MAY BE RAGGED: nothing here requires a rectangle, the parser does not produce a non-rectangular table, and a reader that indexes blindly across rows is the thing that breaks. Not normalised into rows and cells because it is read as a whole, written as a whole, and never joined against — the same argument V61 makes for test_run.scope_request.
    /// </summary>
    public string? Datatable { get; private set; }

    /// <summary>
    /// RETIRED §239 (audit C4). No longer mapped by TestStep and no longer on the contract&apos;s TestStep or TestStepInput. Left populated and NOT nulled: the reference resolved to nothing on every read path, so the step&apos;s text is action and always was, and there is no content to migrate out of here. DROP COLUMN is owed to a later slice, per expand-contract. A case saved after §239 writes NULL here, because the field left the payload — so this column drains naturally rather than by an UPDATE.
    /// </summary>
    public Guid? SharedStepId { get; private set; }
}
