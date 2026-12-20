using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The seeded reference data — the 41-key permission catalogue and the built-in roles — against the contract's
/// <c>PermissionKey</c>, the SPA's permission areas and roles spec §A3, plus the tier boundaries the spec draws.
/// Ported from <c>backend/src/test/java/com/tcms/schema/SeedDataTest.java</c>.
/// </summary>
/// <remarks>Read-only: every test reads the instance-level reference rows through <c>tcms_app</c>, as the application does.</remarks>
[TestFixture]
public sealed class SeedDataTests : InProcessTest
{
    private const string InstanceAdmin = "Instance Admin";
    private const string CompanyAdmin = "Company Admin";
    private const string Manager = "Manager";
    private const string Member = "Member";
    private const string AutomationService = "Automation Service";
    private const string AccountManager = "Account Manager";
    private const string Finance = "Finance";
    private const string CompanyMember = "Company Member";
    private const string Agent = "Agent";

    /// <summary>
    /// Cells where the seed and §A3 disagree by decision (<c>"Role / key"</c>). None today: the four that did were
    /// <c>company:read</c> rows of roles V16 retired.
    /// </summary>
    private static readonly IReadOnlySet<string> MatrixDivergenceByDecision = new HashSet<string>(StringComparer.Ordinal);

    private SqlSession? session;

    private SqlSession Session => session ?? throw new InvalidOperationException("SetUp has not opened the session.");

    private ReferenceDataProbe ReferenceData => new(Connections);

    [SetUp]
    public async Task OpenAnAppSession()
    {
        session = await SqlSession.AppAsync(Connections, Cancellation);
    }

    [TearDown]
    public async Task CloseTheSession()
    {
        await Session.DisposeAsync();
    }

    [Test]
    public async Task Should_MatchTheContractsPermissionKeyBothWays_When_TheCatalogueIsSeeded()
    {
        var seeded = (await Session.StringsAsync("SELECT key FROM permission", Cancellation)).ToHashSet(StringComparer.Ordinal);
        var contract = (await PermissionDocuments.ContractPermissionKeysAsync(Cancellation)).ToHashSet(StringComparer.Ordinal);

        Assert.Multiple(() =>
        {
            Assert.That(seeded.Except(contract), Is.Empty, "seeded keys the contract's closed PermissionKey does not declare");
            Assert.That(contract.Except(seeded), Is.Empty, "contract keys nothing seeds: no grant of them can ever be made");
            Assert.That(seeded, Has.Count.EqualTo(41), "spec Part A3: 89 before V16, which retires 51 and adds 3");
        });
    }

    [Test]
    public async Task Should_MatchTheSpasPermissionAreas_When_TheCatalogueIsSeeded()
    {
        var keys = await Session.StringsAsync("SELECT key FROM permission ORDER BY key", Cancellation);
        var areas = await Session.StringsAsync("SELECT area FROM permission ORDER BY key", Cancellation);
        var spa = await PermissionDocuments.SpaPermissionAreasAsync(Cancellation);

        var seeded = keys.Zip(areas).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);

        Assert.That(seeded, Is.EquivalentTo(spa),
            "permission.area and lib/permissions.ts group one catalogue two ways; agreeing is the column's only reason to exist");
    }

    [Test]
    public async Task Should_HoldEveryCellOfSpecA3_When_TheRolesAreSeeded()
    {
        var spec = await PermissionDocuments.RolesSpecMatrixAsync(Cancellation);
        var seeded = await ReferenceData.AllGrantsAsync(spec.Held.Keys, Cancellation);

        var comparison = MatrixComparison.Of(spec, seeded, MatrixDivergenceByDecision);

        Assert.Multiple(() =>
        {
            Assert.That(spec.Keys, Has.Count.EqualTo(41), "§A3 parsed as fewer keys than the catalogue: a table stopped parsing");
            Assert.That(comparison.Unexplained, Is.Empty, "cells where the seed and roles spec §A3 disagree; the spec is authoritative");
            Assert.That(comparison.Explained, Is.EquivalentTo(MatrixDivergenceByDecision),
                "divergences-by-decision that no longer diverge: delete the entry");
        });
    }

    [Test]
    public async Task Should_SeedSixPersonRolesTheBaselineAndTheTwoCeilings_When_TheRolesAreSeeded()
    {
        var builtIn = await Session.StringsAsync("SELECT name || ' / ' || scope FROM role WHERE built_in ORDER BY name", Cancellation);
        var custom = await Session.StringsAsync("SELECT name FROM role WHERE NOT built_in", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(builtIn, Is.EquivalentTo(new[]
            {
                $"{InstanceAdmin} / SYSTEM",
                $"{CompanyAdmin} / COMPANY",
                $"{AccountManager} / COMPANY",
                $"{Finance} / COMPANY",
                $"{Manager} / PROJECT",
                $"{Member} / PROJECT",
                $"{AutomationService} / PROJECT",
                $"{CompanyMember} / COMPANY",
                $"{Agent} / PROJECT",
            }), "an addition is a new tier and needs a spec decision (spec A2)");
            Assert.That(custom, Is.Empty, "nothing seeds a non-built-in role while custom roles do not exist");
        });
    }

    [Test]
    public async Task Should_MakeExactlyThreeRolesUnassignable_When_TheRolesAreSeeded()
    {
        var unassignable = await Session.StringsAsync("SELECT name FROM role WHERE NOT assignable ORDER BY name", Cancellation);

        Assert.That(unassignable, Is.EqualTo(new[] { Agent, AutomationService, CompanyMember }),
            "a consequence of membership and two credential ceilings; nobody is ever any of them");
    }

    [Test]
    public async Task Should_MakeTheSixPersonRolesAssignable_When_TheRolesAreSeeded()
    {
        var assignable = await Session.StringsAsync("SELECT name FROM role WHERE assignable ORDER BY name", Cancellation);

        Assert.That(assignable, Is.EqualTo(new[] { AccountManager, CompanyAdmin, Finance, InstanceAdmin, Manager, Member }));
    }

    [Test]
    public async Task Should_GrantAgentExactlyWhatMemberHolds_When_TheRolesAreSeeded()
    {
        var agent = await ReferenceData.GrantsOfAsync(Agent, Cancellation);
        var member = await ReferenceData.GrantsOfAsync(Member, Cancellation);

        Assert.That(agent, Is.EquivalentTo(member), "an assistant does Member work and nothing else (spec §A6a)");
    }

    [Test]
    public async Task Should_SeparateMemberFromManagerByExactlyFiveKeys_When_TheRolesAreSeeded()
    {
        var member = await ReferenceData.GrantsOfAsync(Member, Cancellation);
        var manager = await ReferenceData.GrantsOfAsync(Manager, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(manager.Except(member), Is.EquivalentTo(new[]
            {
                "project:audit", "project:members", "project:settings", "release:cut", "time:approve",
            }), "what spec §A4 reserves for the Manager");
            Assert.That(member.Except(manager), Is.Empty, "the tiers differ by what is added, never by what is taken away");
        });
    }

    [Test]
    public async Task Should_GrantTheMemberBaselineOnlyCompanyRead_When_TheRolesAreSeeded()
    {
        var grants = await ReferenceData.GrantsOfAsync(CompanyMember, Cancellation);
        var scope = await Session.StringsAsync("SELECT scope FROM role WHERE name = 'Company Member'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(grants, Is.EqualTo(new[] { "company:read" }));
            Assert.That(scope, Is.EqualTo(new[] { "COMPANY" }), "a PROJECT-scope baseline is unreachable from evaluateCompanyWide");
        });
    }

    [Test]
    public async Task Should_GrantInstanceAdminTheWholeCatalogueWithNoWildcard_When_TheRolesAreSeeded()
    {
        var missing = await Session.StringsAsync(
            """
            SELECT p.key FROM permission p
             WHERE NOT EXISTS (SELECT 1 FROM role_permission rp JOIN role r ON r.id = rp.role_id
                                WHERE r.name = 'Instance Admin' AND rp.permission_key = p.key)
             ORDER BY p.key
            """,
            Cancellation);
        var wildcards = await Session.StringsAsync("SELECT key FROM permission WHERE key LIKE '%*%'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(missing, Is.Empty, "a later migration added a permission without extending the derived grant");
            Assert.That(wildcards, Is.Empty, "there is no wildcard permission in this model (plan §6b)");
        });
    }

    [Test]
    public async Task Should_KeepMoneyWithFinanceAndTheAdmins_When_TheRolesAreSeeded()
    {
        var leaks = await Session.StringsAsync(
            """
            SELECT r.name || ' / ' || rp.permission_key
              FROM role_permission rp JOIN role r ON r.id = rp.role_id
             WHERE (rp.permission_key LIKE 'billing:%' OR rp.permission_key LIKE 'ratecard:%')
               AND r.name NOT IN ('Instance Admin', 'Company Admin', 'Finance')
             ORDER BY 1
            """,
            Cancellation);
        var moneyKeys = await Session.SingleAsync<long>(
            "SELECT count(*) FROM permission WHERE key LIKE 'billing:%' OR key LIKE 'ratecard:%'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(leaks, Is.Empty, "a role outside Finance and the two admins holds a money key");
            Assert.That(moneyKeys, Is.EqualTo(7), "the money namespaces are seeded: seven keys since V2");
        });
    }

    [Test]
    public async Task Should_KeepCompanyAdminInsideTheClientBoundary_When_TheRolesAreSeeded()
    {
        var systemGrants = await Session.StringsAsync(
            """
            SELECT rp.permission_key FROM role_permission rp
              JOIN role r ON r.id = rp.role_id
              JOIN permission p ON p.key = rp.permission_key
             WHERE r.name = 'Company Admin' AND p.area = 'system'
            """,
            Cancellation);
        var companyAdmin = await ReferenceData.GrantsOfAsync(CompanyAdmin, Cancellation);
        var manager = await ReferenceData.GrantsOfAsync(Manager, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(systemGrants, Is.Empty, "SYSTEM-area keys are the operator's alone (spec A4)");
            Assert.That(companyAdmin, Is.SupersetOf(manager), "Company Admin is Manager plus company configuration");
            Assert.That(companyAdmin, Is.SupersetOf(new[]
            {
                "company:settings", "company:members", "company:teams", "company:vocabulary", "company:idp", "project:create",
                "token:issue", "audit:view",
            }));
        });
    }

    [Test]
    public async Task Should_GrantProjectReadToEveryProjectRoleWithGrants_When_TheRolesAreSeeded()
    {
        var inert = await Session.StringsAsync(
            """
            SELECT r.name FROM role r
             WHERE r.scope = 'PROJECT'
               AND EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id)
               AND NOT EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id AND rp.permission_key = 'project:read')
             ORDER BY r.name
            """,
            Cancellation);

        Assert.That(inert, Is.Empty, "a PROJECT role without project:read answers 404 to everything it holds");
    }

    [Test]
    public async Task Should_HoldTeamsAndMembersTogether_When_TheRolesAreSeeded()
    {
        var split = await Session.StringsAsync(
            """
            SELECT r.name FROM role r
             WHERE EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id AND rp.permission_key = 'company:teams')
                <> EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id AND rp.permission_key = 'company:members')
            """,
            Cancellation);

        Assert.That(split, Is.Empty,
            "a role holding one of the two means the org-chart gate can be tested apart from membership: add its persona");
    }

    [Test]
    public async Task Should_GrantNoKeyWithTwoRestrictiveQualifiers_When_TheRolesAreSeeded()
    {
        var conflicting = await Session.StringsAsync(
            """
            SELECT rp.permission_key || ' -> ' || string_agg(DISTINCT rp.qualifier, ', ')
              FROM role_permission rp WHERE rp.qualifier <> 'ALL'
             GROUP BY rp.permission_key HAVING COUNT(DISTINCT rp.qualifier) > 1
            """,
            Cancellation);

        Assert.That(conflicting, Is.Empty, "the qualifier merge refuses two restrictions rather than picking a winner");
    }

    [Test]
    public async Task Should_CarryNoOwnQualifier_When_TheRolesAreSeeded()
    {
        var own = await Session.StringsAsync(
            "SELECT r.name || ' / ' || rp.permission_key FROM role_permission rp JOIN role r ON r.id = rp.role_id WHERE rp.qualifier = 'OWN'",
            Cancellation);
        var qualifiers = await Session.StringsAsync("SELECT DISTINCT qualifier FROM role_permission ORDER BY 1", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(own, Is.Empty, "V51 removed authorship-scoped CRUD; spec §A5 must say so before it returns");
            Assert.That(qualifiers, Is.EqualTo(new[] { "ALL" }), "the qualifiers in play since V52");
        });
    }

    [Test]
    public async Task Should_LeaveEveryGrantUnqualified_When_TheRolesAreSeeded()
    {
        var qualified = await Session.StringsAsync(
            """
            SELECT r.name || ' / ' || rp.permission_key || ' = ' || rp.qualifier
              FROM role_permission rp JOIN role r ON r.id = rp.role_id WHERE rp.qualifier <> 'ALL'
            """,
            Cancellation);
        var grants = await Session.SingleAsync<long>("SELECT count(*) FROM role_permission", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(qualified, Is.Empty, "a narrowing came back; decide it in the spec first");
            Assert.That(grants, Is.GreaterThan(0), "the rows the filter above reads exist, so its emptiness means something");
        });
    }

    [Test]
    public async Task Should_GrantAutomationServiceExactlyTheFourOfSpecA6_When_TheRolesAreSeeded()
    {
        var grants = await ReferenceData.GrantsOfAsync(AutomationService, Cancellation);

        Assert.That(grants, Is.EquivalentTo(new[] { "project:read", "case:create", "result:submit", "issue:write" }),
            "a leaked CI token must not edit or delete a real case, close a run or change the project");
    }

    [TestCase(CompanyAdmin)]
    [TestCase(AccountManager)]
    [TestCase(Finance)]
    public async Task Should_GrantCompanyReadExplicitly_When_TheRoleIsHeldByAMember(string role)
    {
        var grants = await ReferenceData.GrantsOfAsync(role, Cancellation);

        Assert.That(grants, Does.Contain("company:read"), $"{role}: one uniform mechanism, every check a real permission check (spec A3)");
    }

    [TestCase(AutomationService)]
    [TestCase(Agent)]
    public async Task Should_WithholdCompanyRead_When_TheRoleIsCarriedByAToken(string role)
    {
        var grants = await ReferenceData.GrantsOfAsync(role, Cancellation);

        Assert.That(grants, Does.Not.Contain("company:read"), $"{role}: a token is not a member and no evaluation path could answer it");
    }

    [Test]
    public async Task Should_GiveEveryPermissionAnAreaAndADescription_When_TheCatalogueIsSeeded()
    {
        var incomplete = await Session.StringsAsync(
            "SELECT key FROM permission WHERE coalesce(area, '') = '' OR coalesce(description, '') = '' ORDER BY key", Cancellation);

        Assert.That(incomplete, Is.Empty, "a permission with no area has nowhere to render on the roles screen");
    }

    [Test]
    public async Task Should_AddNothing_When_TheInstanceAdminGrantIsSeededAgain()
    {
        var before = await Session.SingleAsync<long>("SELECT count(*) FROM role_permission", Cancellation);

        await Session.ExecuteAsync(
            """
            INSERT INTO role_permission (role_id, permission_key)
            SELECT '10000000-0000-4000-8000-000000000001', key FROM permission
            ON CONFLICT DO NOTHING
            """,
            Cancellation);
        var after = await Session.SingleAsync<long>("SELECT count(*) FROM role_permission", Cancellation);

        Assert.That(after, Is.EqualTo(before), "re-running V3's derived grant changes nothing");
    }
}
