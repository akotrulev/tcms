using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The <c>company_id</c> rule of ERD §0.1, computed from the migrated catalogue rather than read for: every
/// table not on the ERD's exception list is company-owned — <c>company_id uuid NOT NULL</c> leading every index
/// and unique constraint that includes it, row-level security enabled and forced under the one isolation
/// predicate — and no table on the list carries a policy.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/SchemaConventionTest.java</c>.
/// </summary>
/// <remarks>
/// The exception list is <see cref="ErdExceptionList"/>, parsed from the ERD itself; the Java kept a second copy
/// in the test. Its <c>flyway_schema_history</c> is the .NET journal, <c>schema_versions</c> (plan 025 D5).
/// </remarks>
[TestFixture]
public sealed class SchemaConventionTests : InProcessTest
{
    private const string IsolationPredicate =
        "(company_id = (NULLIF(current_setting('app.current_company'::text, true), ''::text))::uuid)";

    private IReadOnlySet<string> instanceLevel = new HashSet<string>();

    private CatalogProbe Catalog => new(Connections);

    [OneTimeSetUp]
    public async Task ReadTheExceptionList()
    {
        instanceLevel = await ErdExceptionList.ReadAsync(Cancellation);
    }

    [Test]
    public async Task Should_CarryANotNullUuidCompanyId_When_ATableIsNotOnTheExceptionList()
    {
        var tables = await Catalog.TablesAsync(Cancellation);
        var companyIds = await Catalog.CompanyIdColumnsAsync(Cancellation);

        var companyOwned = tables.Where(table => !instanceLevel.Contains(table)).ToList();
        var missing = companyOwned.Where(table => !companyIds.ContainsKey(table)).ToList();
        var nullable = companyOwned.Where(table => companyIds.TryGetValue(table, out var column) && !column.NotNull).ToList();
        var notUuid = companyOwned.Where(table => companyIds.TryGetValue(table, out var column) && column.TypeName != "uuid").ToList();

        Assert.Multiple(() =>
        {
            Assert.That(companyOwned, Is.Not.Empty, "fixture precondition: company-owned tables were found");
            Assert.That(missing, Is.Empty,
                "tables with no company_id: unfilterable and un-RLS-able. Add company_id UUID NOT NULL, or decide the "
                + "table is instance-level in ERD §0.1");
            Assert.That(nullable, Is.Empty, "tables whose company_id is nullable: a NULL discriminator matches no policy");
            Assert.That(notUuid, Is.Empty, "tables whose company_id is not a uuid");
        });
    }

    [Test]
    public async Task Should_LeadWithCompanyId_When_AnIndexOnACompanyOwnedTableIncludesIt()
    {
        var indexes = await Catalog.IndexesAsync(Cancellation);

        var trailing = indexes
            .Where(index => !instanceLevel.Contains(index.Table))
            .Where(index => index.Columns.Contains("company_id") && index.Columns[0] != "company_id")
            .Select(index => $"{index.Table}.{index.Index} ({string.Join(", ", index.Columns)})")
            .ToList();
        var checkedIndexes = indexes.Count(index => index.Columns.Contains("company_id"));

        Assert.Multiple(() =>
        {
            Assert.That(checkedIndexes, Is.GreaterThan(0), "fixture precondition: indexes including company_id were found");
            Assert.That(trailing, Is.Empty,
                "indexes and unique constraints where company_id is present but not leading (ERD §0.1 point 3)");
        });
    }

    [Test]
    public async Task Should_EnableAndForceRowSecurityWithAPolicy_When_ATableIsCompanyOwned()
    {
        var tables = await Catalog.RowSecurityAsync(Cancellation);
        var policies = await Catalog.PoliciesAsync(Cancellation);

        var companyOwned = tables.Where(table => !instanceLevel.Contains(table.Table)).ToList();
        var withPolicy = policies.Select(policy => policy.Table).ToHashSet(StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(companyOwned.Where(table => !table.Enabled).Select(table => table.Table), Is.Empty,
                "company-owned tables without ROW LEVEL SECURITY enabled");
            Assert.That(companyOwned.Where(table => !table.Forced).Select(table => table.Table), Is.Empty,
                "company-owned tables with ENABLE but not FORCE: the owner bypasses plain ENABLE");
            Assert.That(companyOwned.Where(table => !withPolicy.Contains(table.Table)).Select(table => table.Table), Is.Empty,
                "company-owned tables with RLS on and no policy");
        });
    }

    [Test]
    public async Task Should_CarryTheOneIsolationPredicate_When_ATableHasAPolicy()
    {
        var policies = await Catalog.PoliciesAsync(Cancellation);

        var divergent = policies
            .Where(policy => policy.Name != "company_isolation" || policy.Using != IsolationPredicate || policy.WithCheck is not null)
            .Select(policy => $"{policy.Table}: {policy.Name} USING {policy.Using} WITH CHECK {policy.WithCheck}")
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(divergent, Is.Empty,
                "policies that are not company_isolation with the exact predicate and no explicit WITH CHECK");
            Assert.That(policies, Has.Count.EqualTo(132),
                "109 of the port's schema, V17's upload_link, V19's stack, V23's github_connection and issue_pull_request, V24's server_agent and ai_job, V26's release_area, V37's issue_dependency, V38's release_check, V39's release_pack_entry, V40's refinement_proposal and refinement_item V41's seven runbook tables, V42's issue_case_suggestion V43's release_finding and release_finding_note and V44's project_digest: a new company-owned table moves it deliberately");
        });
    }

    [Test]
    public async Task Should_CarryNoPolicy_When_ATableIsInstanceLevel()
    {
        var policies = await Catalog.PoliciesAsync(Cancellation);

        var policed = policies.Where(policy => instanceLevel.Contains(policy.Table)).Select(policy => policy.Table).ToList();

        Assert.That(policed, Is.Empty, "instance-level tables must carry no company_id policy: they are read before any company");
    }

    [Test]
    public async Task Should_NameOnlyExistingTables_When_TheExceptionListIsRead()
    {
        var tables = (await Catalog.TablesAsync(Cancellation)).ToHashSet(StringComparer.Ordinal);

        var stale = instanceLevel.Where(table => !tables.Contains(table)).Order(StringComparer.Ordinal).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(instanceLevel, Has.Count.EqualTo(17), "ERD §0.1 lists seventeen instance-level tables");
            Assert.That(stale, Is.Empty, "ERD §0.1 exceptions that name no table: a silent hole once a table is renamed");
        });
    }
}
