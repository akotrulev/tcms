using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// Every table is walked or excluded — the export's half of ERD §0.1's argument. Ported from the Java
/// <c>ExportTablesTest</c> (<c>backend/src/test/java/com/tcms/provisioning/</c>), which asked the product's
/// <c>ExportTables.classify</c>; here the question goes to an archive the verb wrote, whose manifest names every walked
/// and excluded table, and the answer is checked against the live catalogue (<see cref="ExportCoverage"/>).
/// </summary>
/// <remarks>
/// A table can carry <c>company_id</c>, satisfy the tenancy conventions and still be missing from an archive because
/// nothing walks it. The tables come from <c>pg_tables</c>, never a list, so the next table added fails here first.
/// </remarks>
[TestFixture]
public sealed class ExportTablesTests : OperatorVerbTest
{
    private static readonly string[] ExclusionReasons = ["INSTANCE_REFERENCE", "CREDENTIAL_ONLY", "INSTANCE_INFRASTRUCTURE", "CROSS_COMPANY"];

    private ExportArchive? archive;

    private ExportManifestDto Manifest => (archive ?? throw new InvalidOperationException("SetUp exports a company.")).Manifest;

    [SetUp]
    public async Task ExportAProvisionedCompany()
    {
        var company = await Exports.ProvisionedAsync("exp-tables", Cancellation);
        archive = await Exports.ExportedAsync(company.Slug, Cancellation);
    }

    [Test]
    public async Task Should_WalkOrExcludeEveryTableAndNeverBoth_When_ACompanyIsExported()
    {
        var unclassified = await Coverage.UnclassifiedTablesAsync(Manifest, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unclassified, Is.Empty,
                "tables the export would silently omit: a company-owned table needs a company_isolation policy, an "
                + "instance-level one an exclusion with a reason");
            Assert.That(ExportCoverage.WalkedAndExcluded(Manifest), Is.Empty, "the partition must be a partition");
            Assert.That(Manifest.ExcludedTables.Select(table => table.Reason).Distinct(), Is.SubsetOf(ExclusionReasons),
                "every reason is a known one; SubsetOf compares as a multiset, so the repeats go first (026 D47)");
        });
    }

    [Test]
    public async Task Should_WalkEveryRowSecuredTable_When_ACompanyIsExported()
    {
        var policied = await Coverage.PoliciedTablesAsync(Cancellation);
        var notWalked = await Coverage.PoliciedButNotWalkedAsync(Manifest, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(policied, Is.Not.Empty, "precondition: policies were found, or this asserts nothing");
            Assert.That(notWalked, Is.Empty,
                "tables with a company_isolation policy are client data by definition; leaving one out still opens and parses");
        });
    }

    [Test]
    public async Task Should_NameOnlyExistingTables_When_ExclusionsAreListed()
    {
        var stale = await Coverage.ExclusionsNamingNoTableAsync(Manifest, Cancellation);

        Assert.That(stale, Is.Empty, "a rename must not drop a table's classification into a name nothing matches");
    }

    [Test]
    public void Should_WalkCompanyAppUserAndMembershipInvitation_When_ACompanyIsExported()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ExportCoverage.Walked(Manifest), Is.SupersetOf(new[] { "company", "app_user", "membership_invitation" }),
                "without app_user the archive is a graph of UUIDs, which fails the GDPR half of the goal");
            Assert.That(ExportCoverage.Excluded(Manifest).Intersect(["company", "app_user", "membership_invitation"]), Is.Empty);
        });
    }

    [Test]
    public void Should_ListWalkedTablesAlphabeticallyOnce_When_ACompanyIsExported()
    {
        var walked = ExportCoverage.Walked(Manifest);

        Assert.Multiple(() =>
        {
            Assert.That(walked, Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal), "two archives must be diffable");
            Assert.That(walked, Is.Unique);
        });
    }
}
