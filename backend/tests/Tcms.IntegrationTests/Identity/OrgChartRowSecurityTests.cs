using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// RLS backstops the org chart's tables: a <c>tcms_app</c> session with no company — never set, or recycled to
/// <c>''</c> after one — reads <c>company_membership</c>, <c>team_membership</c> and <c>role_assignment</c> as zero
/// rows, failing closed rather than open or with an error. Ported from the two RLS arms of
/// <c>backend/src/test/java/com/tcms/identity/OrgChartEndpointTest.java</c>'s Tenancy group; the rest of that group is
/// <see cref="OrgChartEndpointTests"/>' <c>CrossCompany_</c> tests.
/// </summary>
/// <remarks>
/// In process: both arms connect as <c>tcms_app</c>, and the suite has only the owner's connection to compose's Java
/// database. The rows exist (checked as the superuser first), so zero is the policy's answer, not an empty table. The
/// class name keeps clear of the 025 <c>~Tenancy</c> filter.
/// </remarks>
[TestFixture]
public sealed class OrgChartRowSecurityTests : InProcessTest
{
    private Guid north;

    [SetUp]
    public async Task SeedAStaffedCompany()
    {
        north = await Seed.NamedCompanyAsync("Northwind", Cancellation);
        var atlas = await Seed.NamedProjectAsync(north, "ATL", "Atlas", Cancellation);
        var memberId = await Seed.ActiveMemberAsync(north, "rls-member", "M. Member", Cancellation);
        var team = await Seed.TeamAsync(north, "QA", Cancellation);
        await Seed.TeamMemberAsync(north, team, memberId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Member, memberId, atlas, Cancellation); // 034: was Viewer. A Member: any grant puts a row behind RLS.
    }

    [TestCase("company_membership")]
    [TestCase("team_membership")]
    [TestCase("role_assignment")]
    public async Task Should_ReadZeroRows_When_TheAppSessionHasNeverHadACompany(string table)
    {
        await using var connection = await Connections.OpenAppAsync(Cancellation);

        var present = await Probe.CountCompanyRowsAsSuperuserAsync(table, north, Cancellation);
        var visible = await TenancyProbe.CountRowsAsync(connection, table, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(present, Is.GreaterThan(0), $"{table} has rows to hide");
            Assert.That(visible, Is.Zero, "company_id = NULL is never true: closed, not open");
        });
    }

    [TestCase("company_membership")]
    [TestCase("team_membership")]
    [TestCase("role_assignment")]
    public async Task Should_ReadZeroRows_When_TheAppSessionWasRecycledAfterACompany(string table)
    {
        await using var connection = await Connections.OpenAppRecycledAfterCompanyAsync(north, Cancellation);

        var present = await Probe.CountCompanyRowsAsSuperuserAsync(table, north, Cancellation);
        var visible = await TenancyProbe.CountRowsAsync(connection, table, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(present, Is.GreaterThan(0), $"{table} has rows to hide");
            Assert.That(visible, Is.Zero, "'' is the recycled spelling of no company: zero rows, not an error");
        });
    }
}
