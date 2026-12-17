using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Provisioning;

/// <summary>
/// <c>provision-company</c> — a complete, idempotent company, driven through the verb. Ported from the Java
/// <c>CompanyProvisioningServiceTest</c> (<c>backend/src/test/java/com/tcms/provisioning/</c>), which called the
/// service and read its result record; here the verb's stdout is the result (<see cref="VerbOutput"/>), with the
/// Java command's words. Plus D19's case from <c>ProjectKeySequenceSchemaTest.provisioningSeedsTheCounter</c>.
/// </summary>
/// <remarks>
/// What is at stake is that a provisioned company is complete: it can classify a case, allocate a display key and
/// record a status, and it has one administrator holding company-wide capability who has not been activated on their
/// behalf. Not ported: <c>doesNotLeakCompanyContext</c> (a Java thread-local; a verb's scopes are its own process's)
/// and the three request-constructor refusals, which become the verb's usage refusals below (plan 026 D21).
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ProvisionCompanyVerbTests : OperatorVerbTest
{
    private static IEnumerable<TestCaseData> MalformedArguments()
    {
        yield return new TestCaseData("Prov Acme!", "Prov Acme", null, null, "slug must be lower-case alphanumerics")
            .SetArgDisplayNames("a slug that would not survive a URL");
        yield return new TestCaseData("prov-bad-key", "Prov", "olb", "Online Banking", "project key must be 2–10 upper-case letters or digits")
            .SetArgDisplayNames("a project key outside the contract's pattern");
        yield return new TestCaseData("prov-blank", "  ", null, null, "Missing required argument --name")
            .SetArgDisplayNames("a blank required argument");
    }

    [Test]
    public async Task Should_CreateAnActiveCompanyKeepingItsSlug_When_TheSlugIsNew()
    {
        var draft = CompanyDraft.For("prov-fresh", Ids);

        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var company = await Rows.CompanyAsync(provisioned.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(provisioned.PartOutcome("company"), Is.EqualTo("created"), provisioned.Run.ToString());
            Assert.That(company, Is.EqualTo(new CompanyRow(draft.Slug, draft.Name, "ACTIVE")));
        });
    }

    [Test]
    public async Task Should_CopyTheThreeCompanyVocabularies_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-vocab", Ids), Cancellation);

        var dimensions = await Rows.CompanyDimensionKeysAsync(provisioned.CompanyId, Cancellation);
        var values = await Rows.ClassificationValueCountAsync(provisioned.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(dimensions, Is.EquivalentTo(new[] { "test_type", "test_level", "execution_phase" }));
            Assert.That(values, Is.EqualTo(20L), "Type and Level are separate axes (plan §6d): 8 + 7 + 5 values");
        });
    }

    [Test]
    public async Task Should_SeedFiveKeyCountersFromOne_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-keys", Ids), Cancellation);

        var counters = await Rows.KeyCountersAsync(provisioned.CompanyId, Cancellation);
        var keys = new DisplayKeyFlow(App);
        var first = await keys.AllocateAsync(provisioned.CompanyId, DisplayKeyEntityType.Case, 1, Cancellation);
        var block = await keys.AllocateAsync(provisioned.CompanyId, DisplayKeyEntityType.Case, 500, Cancellation);
        var after = await keys.AllocateAsync(provisioned.CompanyId, DisplayKeyEntityType.Case, 1, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(counters, Is.EquivalentTo(new[]
            {
                new KeyCounterRow("CASE", "TC-", 1),
                new KeyCounterRow("SUITE", "TS-", 1),
                new KeyCounterRow("PLAN", "TP-", 1),
                new KeyCounterRow("RUN", "TR-", 1),
                new KeyCounterRow("DOC_PAGE", "DOC-", 1),
            }), "display keys are 1-based (§6t)");
            Assert.That(first.FirstValue, Is.EqualTo(1L), "a missing counter allocates nothing: the V5 defect");
            Assert.That(block.FirstValue, Is.EqualTo(2L));
            Assert.That(after.FirstValue, Is.EqualTo(502L));
        });
    }

    [Test]
    public async Task Should_InviteTheFirstAdministratorWithoutActivatingThem_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-admin", Ids), Cancellation);

        var membership = await Access.MembershipAsync(provisioned.CompanyId, provisioned.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(provisioned.PartOutcome("admin account"), Is.EqualTo("created"), provisioned.Run.ToString());
            Assert.That(provisioned.PartOutcome("company membership (invited)"), Is.EqualTo("created"));
            Assert.That(membership, Is.EqualTo(new MembershipRow(MembershipState.Invited, CompanyDraft.DefaultAdminName, null)),
                "an operator who could activate a client's administrator on their behalf is an audit finding");
            Assert.That(provisioned.InvitationLink, Does.StartWith($"{TcmsAppFactory.InvitationBaseUrl}/accept-invitation?token="));
        });
    }

    [Test]
    public async Task Should_GrantCompanyAdminAtCompanyLevel_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-grant", Ids), Cancellation);

        var grants = await Rows.GrantsOfAsync(provisioned.CompanyId, provisioned.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(provisioned.PartOutcome("Company Admin grant"), Is.EqualTo("created"), provisioned.Run.ToString());
            Assert.That(grants.Where(grant => grant.RoleId != RoleIds.CompanyMember), Is.EqualTo(new[]
            {
                new CompanyGrantRow(RoleIds.CompanyAdmin, null, provisioned.CompanyId, null),
            }), "a per-project grant would silently exclude every project the client creates afterwards");
        });
    }

    [Test]
    public async Task Should_GrantTheCompanyReadBaselineUnattributed_When_TheCompanyIsNew()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-baseline", Ids), Cancellation);

        var grants = await Rows.GrantsOfAsync(provisioned.CompanyId, provisioned.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(provisioned.BaselineGrantsCreated, Is.EqualTo(1), provisioned.Run.ToString());
            Assert.That(grants, Does.Contain(new CompanyGrantRow(RoleIds.CompanyMember, null, provisioned.CompanyId, null)),
                "nobody decided this grant, so nobody's name goes on it (handoff §43)");
        });
    }

    [Test]
    public async Task Should_RepairTheBaselineAndSaySo_When_RunAgainAfterTheBaselineWasRemoved()
    {
        var draft = CompanyDraft.For("prov-topup", Ids);
        var first = await Verbs.ProvisionedAsync(draft, Cancellation);
        await Seed.DeleteCompanyReadBaselineAsync(first.CompanyId, first.AdminUserId, Cancellation);

        var second = await Verbs.ProvisionedAsync(draft, Cancellation);
        var third = await Verbs.ProvisionedAsync(draft, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(second.BaselineGrantsCreated, Is.EqualTo(1), $"re-running is the supported repair path (V5):{Environment.NewLine}{second.Run}");
            Assert.That(second.WasNoOp, Is.False, "a run that repaired something must not report 'nothing to do'");
            Assert.That(third.BaselineGrantsCreated, Is.EqualTo(0), third.Run.ToString());
            Assert.That(third.WasNoOp, Is.True);
        });
    }

    [Test]
    public async Task Should_RecordOneUnattributedInstanceAuditEvent_When_TheCompanyIsNew()
    {
        var draft = CompanyDraft.For("prov-audit", Ids);

        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var events = await Rows.InstanceAuditEventsAsync(provisioned.CompanyId, Cancellation);
        Assert.That(events, Has.Count.EqualTo(1), "one run, one entry in the operator trail");
        Assert.Multiple(() =>
        {
            Assert.That(events[0].Action, Is.EqualTo("company.provision"));
            Assert.That(events[0].TargetType, Is.EqualTo("company"));
            Assert.That(events[0].ActorUserId, Is.Null, "an unattended CLI run invents no actor");
            Assert.That(events[0].Changes["slug"], Is.EqualTo(draft.Slug));
            Assert.That(events[0].Changes["companyCreated"], Is.EqualTo("true"));
            Assert.That(events[0].Changes["adminEmail"], Is.EqualTo(draft.AdminEmail));
        });
    }

    [Test]
    public async Task Should_SeedStatusesFeatureAndADefaultConfiguration_When_AFirstProjectIsAsked()
    {
        var draft = CompanyDraft.For("prov-project", Ids).WithFirstProject("OLB", "Prov Online Banking");

        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var projectId = provisioned.ProjectId ?? throw new AssertionException($"no project id was printed:{Environment.NewLine}{provisioned.Run}");
        var statuses = await Rows.CaseStatusNamesAsync(provisioned.CompanyId, projectId, Cancellation);
        var dimensions = await Rows.ProjectDimensionKeysAsync(provisioned.CompanyId, projectId, Cancellation);
        var configurations = await Rows.DefaultConfigurationCountAsync(provisioned.CompanyId, projectId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(provisioned.PartOutcome("first project"), Is.EqualTo("created"), provisioned.Run.ToString());
            Assert.That(statuses, Is.EquivalentTo(new[] { "Passed", "Failed", "Blocked", "Skipped", "Retest", "Untested", "WIP" }));
            Assert.That(dimensions, Is.EqualTo(new[] { "feature" }), "Feature is the one project-level dimension, seeded empty");
            Assert.That(configurations, Is.EqualTo(1L), "a project without a default configuration cannot record a run");
        });
    }

    [Test]
    public async Task Should_SeedTheFirstProjectsIssueKeyCounterAtOne_When_AFirstProjectIsAsked()
    {
        var draft = CompanyDraft.For("prov-counter", Ids).WithFirstProject("PKC", "Prov Key Counter");

        var provisioned = await Verbs.ProvisionedAsync(draft, Cancellation);

        var projectId = provisioned.ProjectId ?? throw new AssertionException($"no project id was printed:{Environment.NewLine}{provisioned.Run}");
        var nextValue = await new ProjectProbe(Postgres.OwnerConnectionString).KeyCounterNextValueAsync(provisioned.CompanyId, projectId, Cancellation);
        Assert.That(nextValue, Is.EqualTo(1L),
            "provisioning reaches tcms_seed_project_defaults too; a project with no counter allocates no issue key (026 D19)");
    }

    [Test]
    public async Task Should_ProvisionNoProject_When_NoProjectIsAsked()
    {
        var provisioned = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-noproject", Ids), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(provisioned.ProjectId, Is.Null, provisioned.Run.ToString());
            Assert.That(provisioned.PartOutcome("first project"), Is.EqualTo("absent"));
            Assert.That(provisioned.PartOutcome("company"), Is.EqualTo("created"), "a company without a project is complete");
        });
    }

    [Test]
    public async Task Should_CreateNothingAndSaySo_When_RunAgainWithTheSameSlug()
    {
        var draft = CompanyDraft.For("prov-rerun", Ids);
        var first = await Verbs.ProvisionedAsync(draft, Cancellation);

        var second = await Verbs.ProvisionedAsync(draft, Cancellation);

        var values = await Rows.ClassificationValueCountAsync(first.CompanyId, Cancellation);
        var counters = await Rows.KeyCountersAsync(first.CompanyId, Cancellation);
        var grants = await Rows.GrantsOfAsync(first.CompanyId, first.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.CompanyId, Is.EqualTo(first.CompanyId), second.Run.ToString());
            Assert.That(second.AdminUserId, Is.EqualTo(first.AdminUserId));
            Assert.That(second.WasNoOp, Is.True);
            Assert.That(second.PartOutcome("company"), Is.EqualTo("existed"));
            Assert.That(second.PartOutcome("admin account"), Is.EqualTo("existed"));
            Assert.That(second.PartOutcome("company membership (invited)"), Is.EqualTo("existed"));
            Assert.That(second.PartOutcome("Company Admin grant"), Is.EqualTo("existed"));
            Assert.That(second.BaselineGrantsCreated, Is.EqualTo(0));
            Assert.That(values, Is.EqualTo(20L), "a create-if-absent bug duplicates rather than skips");
            Assert.That(counters, Has.Count.EqualTo(5));
            Assert.That(grants, Has.Count.EqualTo(2), "the Company Admin appointment and the baseline, one each");
        });
    }

    [Test]
    public async Task Should_AuditTheSecondRunAsANoOp_When_RunAgainWithTheSameSlug()
    {
        var draft = CompanyDraft.For("prov-audit-twice", Ids);
        await Verbs.ProvisionedAsync(draft, Cancellation);

        var second = await Verbs.ProvisionedAsync(draft, Cancellation);

        var events = await Rows.InstanceAuditEventsAsync(second.CompanyId, Cancellation);
        Assert.That(events, Has.Count.EqualTo(2), "an operator did run it, twice");
        Assert.That(events[0].Changes["noOp"], Is.EqualTo("true"), "the second run changed nothing, and the trail must say so");
    }

    [Test]
    public async Task Should_KeepTheOriginalName_When_RunAgainWithADifferentName()
    {
        var draft = CompanyDraft.For("prov-rename", Ids);
        var first = await Verbs.ProvisionedAsync(draft, Cancellation);

        await Verbs.ProvisionedAsync(draft with { Name = "A Name Somebody Mistyped" }, Cancellation);

        var company = await Rows.CompanyAsync(first.CompanyId, Cancellation);
        Assert.That(company?.DisplayName, Is.EqualTo(draft.Name), "provisioning never renames");
    }

    [Test]
    public async Task Should_ReuseOneAccountWithAMembershipNameEach_When_TwoCompaniesShareAnAdministrator()
    {
        var shared = $"consultant-{Ids.NewId():N}@prov.test";
        var acmeDraft = CompanyDraft.For("prov-multi-a", Ids) with { AdminEmail = shared, AdminName = "A. Consultant" };
        var globexDraft = CompanyDraft.For("prov-multi-b", Ids) with { AdminEmail = shared, AdminName = "Consultant (Vendor)" };
        var acme = await Verbs.ProvisionedAsync(acmeDraft, Cancellation);

        var globex = await Verbs.ProvisionedAsync(globexDraft, Cancellation);

        var inAcme = await Access.MembershipAsync(acme.CompanyId, acme.AdminUserId, Cancellation);
        var inGlobex = await Access.MembershipAsync(globex.CompanyId, globex.AdminUserId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(globex.PartOutcome("admin account"), Is.EqualTo("existed"), globex.Run.ToString());
            Assert.That(globex.AdminUserId, Is.EqualTo(acme.AdminUserId), "one person, one account: the instance-wide email rule");
            Assert.That(inAcme?.DisplayName, Is.EqualTo("A. Consultant"), "per-membership display names (§6u)");
            Assert.That(inGlobex?.DisplayName, Is.EqualTo("Consultant (Vendor)"));
        });
    }

    [Test]
    public async Task Should_CopyVocabulariesTheOtherCompanyCannotSee_When_TwoCompaniesAreProvisioned()
    {
        var a = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-copy-a", Ids), Cancellation);
        var b = await Verbs.ProvisionedAsync(CompanyDraft.For("prov-copy-b", Ids), Cancellation);

        var idsOfA = await Rows.ClassificationValueIdsAsync(a.CompanyId, Cancellation);
        var idsOfB = await Rows.ClassificationValueIdsAsync(b.CompanyId, Cancellation);
        var bSeenFromA = await Rows.ClassificationValuesSeenFromAsync(a.CompanyId, b.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(idsOfA, Has.Count.EqualTo(20));
            Assert.That(idsOfA.Intersect(idsOfB), Is.Empty, "distinct rows, so B renaming a value cannot rename it for A");
            Assert.That(bSeenFromA, Is.EqualTo(0L), "and RLS agrees: A's context sees none of B's rows");
        });
    }

    [TestCaseSource(nameof(MalformedArguments))]
    public async Task Should_RefuseWithUsageAndWriteNothing_When_AnArgumentIsMalformed(
        string slug, string name, string? projectKey, string? projectName, string expectedMessage)
    {
        var draft = new CompanyDraft(slug, name, $"ops-{Ids.NewId():N}@prov.test", CompanyDraft.DefaultAdminName, projectKey, projectName);

        var run = await Verbs.ProvisionAsync(draft, Cancellation);

        var written = await Rows.CompanyExistsAsync(slug, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain(expectedMessage), $"the operator is told which argument is wrong:{Environment.NewLine}{run}");
            Assert.That(run.Stdout, Does.Contain("Usage:"));
            Assert.That(written, Is.False, "refused before a transaction opened");
        });
    }

    [Test]
    public async Task Should_RefuseWithUsage_When_OnlyOneOfTheProjectArgumentsIsGiven()
    {
        var draft = CompanyDraft.For("prov-half-project", Ids) with { ProjectKey = "OLB" };

        var run = await Verbs.ProvisionAsync(draft, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(run.ExitCode, Is.EqualTo(2), run.ToString());
            Assert.That(run.Stdout, Does.Contain("--project-key and --project-name go together"),
                $"a first project keyed from a guess the operator did not make, in an immutable field:{Environment.NewLine}{run}");
        });
    }
}
