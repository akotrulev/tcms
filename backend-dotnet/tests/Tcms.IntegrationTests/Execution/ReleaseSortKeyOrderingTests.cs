using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>release_sort_key</c>, measured against the engine that does the ordering. Ported from
/// <c>backend/src/test/java/com/tcms/execution/ReleaseSortKeyOrderingTest.java</c>.
/// </summary>
/// <remarks>
/// The ordering is Postgres's under the deployment's collation, which is why the precedence flag is a digit and not a trailing
/// <c>~</c>; and the tables that carry the column are under <c>FORCE ROW LEVEL SECURITY</c>, so a bulk rewrite with no company set
/// changes nothing and reports success. Rows are seeded with <c>ReleaseSortKey.Of</c>, so the fixture and the writer cannot
/// drift apart.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ReleaseSortKeyOrderingTests : DotnetOnlyTest
{
    // The last three do not parse as a version and must stay on the far side of every padded numeric.
    private static readonly string[] Releases =
    [
        "4.3.0", "4.3.0-rc.1", "4.3.0-rc.2", "4.3.1", "4.3.0+build.7", "2026-W31", "nightly",
        "12345.12345.12345 hotfix", "123456.0.0",
    ];

    private Guid acme;
    private Guid umbra;

    private ReleaseKeyProbe Keys => new(Connections);

    [SetUp]
    public async Task SeedTheReleases()
    {
        acme = await Seed.CompanyAsync(Cancellation);
        umbra = await Seed.CompanyAsync(Cancellation);
        await Seed.ExecutionFactsAsync(acme, Releases, Cancellation);
        await Seed.ExecutionFactsAsync(umbra, ["4.3.0-rc.1"], Cancellation);
    }

    [Test]
    public async Task Should_SortAReleaseCandidateBeforeItsRelease_When_TheDatabaseOrders()
    {
        var ordered = await Keys.ReleasesInKeyOrderAsync(acme, Cancellation);

        Assert.That(
            ordered.Where(release => release is "4.3.0-rc.1" or "4.3.0-rc.2" or "4.3.0" or "4.3.1"),
            Is.EqualTo(new[] { "4.3.0-rc.1", "4.3.0-rc.2", "4.3.0", "4.3.1" }));
    }

    [Test]
    public async Task Should_NeedTheDigitFlag_When_ATildeSentinelIsANoOpUnderTheCollation()
    {
        await using var session = await SqlSession.OwnerAsync(Connections, Cancellation);

        var tilde = await session.SingleAsync<bool>("SELECT '00004.00003.00000-rc.1' < '00004.00003.00000~'", Cancellation);
        var digit = await session.SingleAsync<bool>("SELECT '00004.00003.00000.0-rc.1' < '00004.00003.00000.1'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(tilde, Is.False, "the trailing '~' does not sort a candidate first here");
            Assert.That(digit, Is.True, "the digit flag does");
        });
    }

    [Test]
    public async Task Should_SortEveryVersionAheadOfNamedBuilds_When_TheDatabaseOrders()
    {
        var ordered = await Keys.ReleasesInKeyOrderAsync(acme, Cancellation);

        Assert.That(ordered.Where(release => release is "4.3.1" or "nightly"), Is.EqualTo(new[] { "4.3.1", "nightly" }));
    }

    [TestCase("nightly")]
    [TestCase("12345.12345.12345 hotfix")]
    [TestCase("123456.0.0")]
    public async Task Should_StoreTheRawText_When_TheReleaseOnlyLooksLikeAVersion(string release)
    {
        var stored = await Keys.StoredKeysAsync(acme, Cancellation);

        Assert.That(stored[release], Is.EqualTo(release));
    }

    [Test]
    public async Task Should_MatchNoRowAndSucceed_When_ABulkUpdateSetsNoCompany()
    {
        await using var session = await SqlSession.OwnerAsync(Connections, Cancellation);

        var rewritten = await session.SingleAsync<long>(
            "WITH rewritten AS (UPDATE execution_fact SET release_sort_key = release_sort_key RETURNING 1) SELECT count(*) FROM rewritten",
            Cancellation);

        var stored = await Keys.StoredKeysAsync(acme, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(rewritten, Is.Zero, "the policy covers the owner a migration runs as");
            Assert.That(stored, Has.Count.EqualTo(9), "the rows are there with a company set");
        });
    }

    [Test]
    public async Task Should_ShowOnlyItsOwnKeys_When_ACompanyReads()
    {
        var stored = await Keys.StoredKeysAsync(umbra, Cancellation);

        Assert.That(stored, Is.EqualTo(new Dictionary<string, string> { ["4.3.0-rc.1"] = "00004.00003.00000.0-rc.1" }));
    }

    [Test]
    public async Task Should_BeCarriedByThreeTables_When_TheCatalogueIsRead()
    {
        var tables = await Keys.TablesWithSortKeyAsync(Cancellation);

        Assert.That(tables, Is.EqualTo(new[] { "execution_fact", "test_execution", "test_run" }));
    }
}
