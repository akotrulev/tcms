using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// The seeded reference data — the 89-key permission catalogue and the built-in roles — against the contract's
/// <c>PermissionKey</c>, the SPA's permission areas and roles spec §A3, plus the tier boundaries the spec draws.
/// Ported from <c>backend/src/test/java/com/tcms/schema/SeedDataTest.java</c>.
/// </summary>
/// <remarks>Read-only: every test reads the instance-level reference rows through <c>tcms_app</c>, as the application does.</remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SeedDataTests : DotnetOnlyTest
{
    private const string InstanceAdmin = "Instance Admin";
    private const string CompanyAdmin = "Company Admin";
    private const string TestLead = "Test Lead";
    private const string TestEngineer = "Test Engineer";
    private const string AutomationService = "Automation Service";
    private const string Viewer = "Viewer";
    private const string ProjectManager = "Project Manager";
    private const string AccountManager = "Account Manager";
    private const string Finance = "Finance";
    private const string CompanyMember = "Company Member";
    private const string Agent = "Agent";

    /// <summary>
    /// Cells where the seed and §A3 disagree by decision: company:read is seeded per role while §A3's COMPANY table
    /// says "Every member", V15's baseline. The row is inert rather than wrong; removing it is a migration and a
    /// spec edit (the Java <c>COMPANY_READ_IS_SEEDED_PER_ROLE</c>).
    /// </summary>
    private static readonly IReadOnlySet<string> MatrixDivergenceByDecision = new HashSet<string>(StringComparer.Ordinal)
    {
        $"{TestLead} / company:read",
        $"{TestEngineer} / company:read",
        $"{Viewer} / company:read",
        $"{ProjectManager} / company:read",
    };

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
            Assert.That(seeded, Has.Count.EqualTo(89), "spec Part A3: 55 at V3, doc:review at V71, 33 at V2");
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
            Assert.That(spec.Keys, Has.Count.EqualTo(89), "§A3 parsed as fewer keys than the catalogue: a table stopped parsing");
            Assert.That(comparison.Unexplained, Is.Empty, "cells where the seed and roles spec §A3 disagree; the spec is authoritative");
            Assert.That(comparison.Explained, Is.EquivalentTo(MatrixDivergenceByDecision),
                "divergences-by-decision that no longer diverge: delete the entry");
        });
    }

    [Test]
    public async Task Should_SeedNineBuiltInRolesPlusTheTwoCeilings_When_TheRolesAreSeeded()
    {
        var builtIn = await Session.StringsAsync("SELECT name || ' / ' || scope FROM role WHERE built_in ORDER BY name", Cancellation);
        var custom = await Session.StringsAsync("SELECT name FROM role WHERE NOT built_in", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(builtIn, Is.EquivalentTo(new[]
            {
                $"{InstanceAdmin} / SYSTEM",
                $"{CompanyAdmin} / COMPANY",
                $"{ProjectManager} / PROJECT",
                $"{AccountManager} / COMPANY",
                $"{Finance} / COMPANY",
                $"{TestLead} / PROJECT",
                $"{TestEngineer} / PROJECT",
                $"{AutomationService} / PROJECT",
                $"{Viewer} / PROJECT",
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
    public async Task Should_MakeTheEightPersonRolesAssignable_When_TheRolesAreSeeded()
    {
        var assignable = await Session.StringsAsync("SELECT name FROM role WHERE assignable ORDER BY name", Cancellation);

        Assert.That(assignable, Is.EqualTo(new[]
        {
            AccountManager, CompanyAdmin, Finance, InstanceAdmin, ProjectManager, TestEngineer, TestLead, Viewer,
        }));
    }

    [Test]
    public async Task Should_GrantAgentTestEngineerMinusCompanyRead_When_TheRolesAreSeeded()
    {
        var agent = await ReferenceData.GrantsOfAsync(Agent, Cancellation);
        var engineer = await ReferenceData.GrantsOfAsync(TestEngineer, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(engineer.Except(agent), Is.EqualTo(new[] { "company:read" }),
                "a reachability exclusion, not a ceiling: a token has no membership baseline");
            Assert.That(agent.Except(engineer), Is.Empty, "an agent that can do what a contributor cannot is no ceiling at all");
            Assert.That(agent.Intersect(new[]
            {
                "case:approve", "suite:approve", "plan:approve", "project:settings", "project:members", "project:audit",
                "integration:manage",
            }), Is.Empty, "approvals and project configuration are Test Lead's");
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
    public async Task Should_SeparateTestEngineerFromTestLeadByApprovalsAndConfiguration_When_TheRolesAreSeeded()
    {
        var engineer = await ReferenceData.GrantsOfAsync(TestEngineer, Cancellation);
        var lead = await ReferenceData.GrantsOfAsync(TestLead, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(lead.Except(engineer).Order(StringComparer.Ordinal), Is.EqualTo(new[]
            {
                "case:approve", "integration:manage", "issue:delete", "issue:import", "issue:workflow", "plan:approve",
                "project:audit", "project:members", "project:settings", "suite:approve",
            }), "the two things spec §A4 names: giving approvals, and managing the project");
            Assert.That(engineer.Except(lead), Is.Empty, "the tiers differ by what is added, never by what is taken away");
            Assert.That(engineer, Is.SupersetOf(new[]
            {
                "suite:delete", "artifact:delete", "run:close", "result:amend", "doc:publish", "plan:delete", "case:delete",
                "evidence:delete", "suite:manage", "case:create", "case:edit", "plan:create", "run:execute", "case:review",
                "suite:review", "plan:review",
            }), "the V51 and V52 grants, every creative permission, and review");
            Assert.That(engineer.Where(key => key.EndsWith(":approve", StringComparison.Ordinal)), Is.Empty,
                "only Lead and above sign off");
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
        var lead = await ReferenceData.GrantsOfAsync(TestLead, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(systemGrants, Is.Empty, "SYSTEM-area keys are the operator's alone (spec A4)");
            Assert.That(companyAdmin, Is.SupersetOf(lead), "Company Admin is Test Lead plus company configuration");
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
    public async Task Should_LetEveryReviewerComment_When_TheRolesAreSeeded()
    {
        var reviewersWhoCannotComment = await Session.StringsAsync(
            """
            SELECT DISTINCT r.name FROM role r JOIN role_permission rp ON rp.role_id = r.id
             WHERE rp.permission_key IN ('case:review', 'suite:review', 'plan:review', 'doc:review')
               AND NOT EXISTS (SELECT 1 FROM role_permission held WHERE held.role_id = r.id AND held.permission_key = 'case:comment')
             ORDER BY r.name
            """,
            Cancellation);

        Assert.That(reviewersWhoCannotComment, Is.Empty, "the comment endpoint is gated on case:comment for every review subject");
    }

    [Test]
    public async Task Should_HoldDocReviewExactlyWherePlanReviewIs_When_TheRolesAreSeeded()
    {
        var docReview = await Session.StringsAsync(HoldersOf, Cancellation, ("key", "doc:review"));
        var planReview = await Session.StringsAsync(HoldersOf, Cancellation, ("key", "plan:review"));
        var area = await Session.StringsAsync("SELECT area FROM permission WHERE key = 'doc:review'", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(docReview, Is.EqualTo(planReview), "doc:review is the fourth rung of the review tier (V71)");
            Assert.That(area, Is.EqualTo(new[] { "review" }));
        });
    }

    [Test]
    public async Task Should_LetEveryApproverEdit_When_TheRolesAreSeeded()
    {
        var approversWhoCannotEdit = await Session.StringsAsync(
            """
            SELECT r.name FROM role r
             WHERE EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id AND rp.permission_key = 'case:approve')
               AND NOT EXISTS (SELECT 1 FROM role_permission rp WHERE rp.role_id = r.id AND rp.permission_key = 'case:edit')
            """,
            Cancellation);

        Assert.That(approversWhoCannotEdit, Is.Empty, "the bulk gate asks only the stronger key");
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
    public async Task Should_GrantArtifactEditUnqualified_When_ARoleHoldsIt()
    {
        var grants = await Session.StringsAsync(
            """
            SELECT r.name || ' / ' || rp.permission_key || ' = ' || rp.qualifier
              FROM role_permission rp JOIN role r ON r.id = rp.role_id
             WHERE rp.permission_key = 'artifact:edit' ORDER BY r.name
            """,
            Cancellation);

        Assert.That(grants, Is.EqualTo(new[]
        {
            "Agent / artifact:edit = ALL",
            "Company Admin / artifact:edit = ALL",
            "Instance Admin / artifact:edit = ALL",
            "Test Engineer / artifact:edit = ALL",
            "Test Lead / artifact:edit = ALL",
        }), "the spec's Artifacts table is authoritative");
    }

    [Test]
    public async Task Should_GrantAutomationServiceExactlyTheEightOfSpecA6_When_TheRolesAreSeeded()
    {
        var grants = await ReferenceData.GrantsOfAsync(AutomationService, Cancellation);

        Assert.That(grants, Is.EquivalentTo(new[]
        {
            "case:read", "case:create", "run:create", "result:submit", "evidence:attach", "project:read", "issue:read", "board:read",
        }), "a token that reads every report is an exfiltration path; one that deletes cases turns a leak into destruction");
    }

    [Test]
    public async Task Should_LetViewerReadCommentAndExportOnly_When_TheRolesAreSeeded()
    {
        var viewer = await ReferenceData.GrantsOfAsync(Viewer, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(viewer, Is.SupersetOf(new[]
            {
                "case:read", "case:comment", "report:view", "report:export", "doc:read", "artifact:read", "project:read", "company:read",
            }), "built for the client reviewing their own coverage (spec A2, A3)");
            Assert.That(viewer.Intersect(new[]
            {
                "case:create", "case:edit", "case:delete", "suite:manage", "doc:edit", "run:execute", "result:submit",
                "workitem:manage", "case:review", "case:approve",
            }), Is.Empty, "Viewer is every entry point's default; anything writable here is everyone's");
        });
    }

    [TestCase(CompanyAdmin)]
    [TestCase(ProjectManager)]
    [TestCase(AccountManager)]
    [TestCase(Finance)]
    [TestCase(TestLead)]
    [TestCase(TestEngineer)]
    [TestCase(Viewer)]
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

    private const string HoldersOf =
        "SELECT r.name FROM role r JOIN role_permission rp ON rp.role_id = r.id WHERE rp.permission_key = @key ORDER BY r.name";
}
