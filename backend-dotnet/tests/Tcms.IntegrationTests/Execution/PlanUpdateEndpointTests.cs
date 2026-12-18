using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>PATCH /projects/{projectId}/plans/{planId}</c> over HTTP, against real Postgres with RLS in force. Ported from
/// <c>backend/src/test/java/com/tcms/execution/PlanUpdateEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Criteria_</c>, <c>Scope_</c>, <c>TagArm_</c>, <c>Sections_</c>, <c>Prose_</c>, <c>Versioning_</c>,
/// <c>Preconditions_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a version row on every save, or on none; an edit dropping a scope it did not mean to touch
/// (a list left out leaves it, <c>[]</c> clears it); a criterion nobody can ever satisfy; and a sibling project's suite in
/// the scope. Each test seeds two fresh companies, the reset the Java made between tests; the display keys are the fresh
/// company's own. Added to the Java class: the anonymous <c>401</c>.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class PlanUpdateEndpointTests : BothBackendsTest
{
    private PlanWorld world = null!;
    private PlanContent content = null!;
    private PlanFlow flow = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheContent()
    {
        var seeder = new PlanSeeder(Seed);
        world = await seeder.SeedAsync("PU", Cancellation);
        content = await seeder.ContentAsync(world, Cancellation);
        flow = new PlanFlow(Api, Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Gate_Should_SaveTheName_When_ATestEngineerEditsALeadsPlan()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var saved = await Api.Plans(engineer).UpdateJsonAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(saved.Name, Is.EqualTo("Release 4.4"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.4"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerWhoReadsThePlanEdits()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var read = await Api.Plans(viewer).GetRawAsync(world.Banking, plan, Cancellation);

        var refused = await Api.Plans(viewer).UpdateJsonRawAsync(world.Banking, plan, PlanBodies.Named("Renamed"), null, Cancellation);

        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without the read a 403 passes as well against a route that does not exist");
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(refused), Does.Not.Contain("plan:edit"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.3"));
            Assert.That(await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantEdits()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await Api.Plans(noGrant).UpdateJsonRawAsync(world.Banking, plan, PlanBodies.Named("Renamed"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would leak that the project exists: " + refused.Content);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_ThePlanIsForeignAbsentOrASiblingProjects()
    {
        var mine = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var theirs = await flow.PlanAsync(lead, world.Mobile, "Mobile 1.0");

        var foreign = await Api.Plans(outsider).UpdateJsonRawAsync(world.Banking, mine, PlanBodies.Named("Renamed"), null, Cancellation);
        var absent = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, Ids.NewId(), PlanBodies.Named("Renamed"), null, Cancellation);
        var sibling = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, theirs, PlanBodies.Named("Renamed"), null, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the other client");
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an id naming nothing");
            Assert.That(sibling.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "only the second path predicate refuses this one");
            Assert.That(await PlanRows.ColumnAsync(world.Acme, theirs, "name", Cancellation), Is.EqualTo("Mobile 1.0"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer401_When_AnEditCarriesNoToken()
    {
        var refused = await Api.Plans(string.Empty).UpdateJsonRawAsync(world.Banking, Ids.NewId(), PlanBodies.Named("Renamed"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Criteria_Should_StoreAndServeThemUnevaluated_When_ExitCriteriaAreSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With(
            "exitCriteria",
            new[]
            {
                PlanBodies.Criterion("pass_rate", ">=", 95, "95% of executed cases pass"),
                PlanBodies.Criterion("coverage", ">=", 90, null),
            });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        var column = await PlanRows.ColumnAsync(world.Acme, plan, "exit_criteria", Cancellation);
        Assert.That(saved.ExitCriteria, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(saved.ExitCriteria[0].Metric, Is.EqualTo("pass_rate"));
            Assert.That(saved.ExitCriteria[0].Value, Is.EqualTo(95d));
            Assert.That(saved.ExitCriteria[0].Label, Is.EqualTo("95% of executed cases pass"));
            Assert.That(saved.ExitCriteria[0].Met, Is.Null, "a plan detail evaluates nothing");
            Assert.That(saved.ExitCriteria[0].Actual, Is.Null);
            Assert.That(saved.ExitCriteria[1].Label, Is.EqualTo("coverage >= 90.0"), "the label is derived when absent");
            Assert.That(column, Does.Contain("pass_rate"));
            Assert.That(column, Does.Contain("coverage"));
        });
    }

    [Test]
    public async Task Criteria_Should_Answer400NamingTheValidMetrics_When_TheMetricIsUnknown()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("pass_rte", ">=", 95, null) });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("exitCriteria"));
            Assert.That(ApiClient.Body(refused), Does.Contain("pass_rte"));
            Assert.That(ApiClient.Body(refused), Does.Contain("pass_rate"), "a closed product vocabulary is not a secret");
            Assert.That(ApiClient.Body(refused), Does.Contain("open_critical"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "exit_criteria", Cancellation), Is.Null);
        });
    }

    [Test]
    public async Task Criteria_Should_Answer400_When_TheOperatorIsUnusable()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("pass_rate", "=>", 95, null) });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "exit_criteria", Cancellation), Is.Null);
    }

    [Test]
    public async Task Criteria_Should_Answer400NamingTheMetric_When_ThereIsNoThreshold()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("pass_rate", ">=", null, null) });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a defaulted 0 is a gate every release meets: " + refused.Content);
        Assert.That(ApiClient.Body(refused), Does.Contain("pass_rate"));
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "exit_criteria", Cancellation), Is.Null);
    }

    [Test]
    public async Task Criteria_Should_KeepTheList_When_AnEditLeavesItOut()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var withCriteria = PlanBodies.Named("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("pass_rate", ">=", 95, null) });
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, withCriteria, null, HttpStatusCode.OK, Cancellation);

        var renamed = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(renamed.ExitCriteria, Has.Count.EqualTo(1), "the rename dialog renders no criteria and must not delete them");
    }

    [Test]
    public async Task Criteria_Should_ClearTheListToAnEmptyArray_When_AnEmptyOneIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var withCriteria = PlanBodies.Named("Release 4.3").With("exitCriteria", new[] { PlanBodies.Criterion("pass_rate", ">=", 95, null) });
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, withCriteria, null, HttpStatusCode.OK, Cancellation);
        var cleared = PlanBodies.Named("Release 4.3").With("exitCriteria", Array.Empty<CaseBody>());

        var emptied = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, cleared, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(emptied.ExitCriteria, Is.Empty);
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "exit_criteria", Cancellation), Is.EqualTo("[]"), "decided to be none, not NULL");
        });
    }

    [Test]
    public async Task Criteria_Should_BeNullColumnsServedAsEmpty_When_ThePlanWasOnlyCreated()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var served = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        var stored = await PlanRows.CriteriaAsync(world.Acme, plan, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(stored, Is.EqualTo(new StoredCriteria(null, null)));
            Assert.That(served.EntryCriteria, Is.Empty);
            Assert.That(served.ExitCriteria, Is.Empty);
        });
    }

    [Test]
    public async Task Scope_Should_ServeTheSuiteAndCaseIds_When_ThePlanIsRead()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);

        var served = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(served.SuiteIds, Is.EqualTo(new[] { content.Payments }));
            Assert.That(served.CaseIds, Is.Empty);
        });
    }

    [Test]
    public async Task Scope_Should_ReplaceTheRows_When_ASuiteIsSwappedAndACaseAdded()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var body = PlanBodies.Named("Release 4.3")
            .With("suiteIds", new[] { content.Login })
            .With("caseIds", new[] { content.PaymentsCase });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(saved.SuiteIds, Is.EqualTo(new[] { content.Login }));
            Assert.That(saved.CaseIds, Is.EqualTo(new[] { content.PaymentsCase }));
            Assert.That(
                await PlanRows.ScopeTargetsAsync(world.Acme, plan, Cancellation),
                Is.EquivalentTo(new[] { content.Login, content.PaymentsCase }));
        });
    }

    [Test]
    public async Task Scope_Should_SurviveARename_When_TheListsAreLeftOut()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);

        var renamed = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(renamed.SuiteIds, Is.EqualTo(new[] { content.Payments }));
            Assert.That(await PlanRows.ScopeTargetsAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { content.Payments }));
        });
    }

    [Test]
    public async Task Scope_Should_Empty_When_AnEmptyListIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", Array.Empty<Guid>());

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(saved.SuiteIds, Is.Empty);
            Assert.That(await PlanRows.ScopeTargetsAsync(world.Acme, plan, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Scope_Should_Answer400WithoutEchoingTheId_When_ASiblingProjectsSuiteIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", new[] { content.MobileSuite });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("suiteIds"));
            Assert.That(ApiClient.Body(refused), Does.Not.Contain(content.MobileSuite.ToString("D")), "it names a folder the reader may not see");
            Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Scope_Should_Answer400_When_ASiblingProjectsCaseIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("caseIds", new[] { content.MobileCase });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Scope_Should_CollapseDuplicates_When_AnIdIsSentTwice()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", new[] { content.Payments, content.Payments, content.Login });

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(await PlanRows.ScopeTargetsAsync(world.Acme, plan, Cancellation), Is.EquivalentTo(new[] { content.Payments, content.Login }));
    }

    [Test]
    public async Task TagArm_Should_ResolveToTheTaggedCase_When_ATagIsInScope()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("tags", new[] { "checkout" });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(saved.Tags, Is.EqualTo(new[] { "checkout" }));
            Assert.That(saved.CaseCount, Is.EqualTo(1), "the case carries the tag and the plan names it nowhere");
        });
    }

    [Test]
    public async Task TagArm_Should_GainACaseWithoutANewVersion_When_ACaseIsTaggedAfterTheEdit()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("tags", new[] { "checkout" });
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);
        var versionBeforeTagging = await PlanRows.ColumnAsync(world.Acme, plan, "current_version_no", Cancellation);

        await Seed.CaseTagAsync(world.Acme, content.PaymentsCase, "checkout", Cancellation);
        var reread = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(reread.CaseCount, Is.EqualTo(2), "no edit happened between the two reads");
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "current_version_no", Cancellation), Is.EqualTo(versionBeforeTagging));
        });
    }

    [Test]
    public async Task TagArm_Should_ResolveToNothing_When_NoCaseCarriesTheTag()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("tags", new[] { "not-a-tag-anyone-uses" });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.CaseCount, Is.Zero, "a tag is free text; an unused one is never refused");
    }

    [Test]
    public async Task Sections_Should_RoundTripInAuthorOrderWithResolvedCounts_When_TwoAreSaved()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With(
            "sections",
            new[]
            {
                PlanBodies.Section("Create an object", [content.PaymentsCase], [], []),
                PlanBodies.Section("Navigation", [], [], ["checkout"]),
            });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Create an object", "Navigation" }), "as submitted, not alphabetical");
        Assert.Multiple(() =>
        {
            Assert.That(saved.Sections[0].Position, Is.Zero);
            Assert.That(saved.Sections[1].Position, Is.EqualTo(1));
            Assert.That(saved.Sections[0].CaseIds, Is.EqualTo(new[] { content.PaymentsCase }));
            Assert.That(saved.Sections[1].Tags, Is.EqualTo(new[] { "checkout" }));
            Assert.That(saved.Sections[0].CaseCount, Is.EqualTo(1));
            Assert.That(saved.Sections[1].CaseCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Sections_Should_CountACaseOnceInThePlan_When_TwoSectionsReachIt()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With(
            "sections",
            new[]
            {
                PlanBodies.Section("Named directly", [content.PaymentsCase], [], []),
                PlanBodies.Section("Via the folder", [], [content.Payments], []),
            });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(saved.Sections.Select(section => section.CaseCount), Is.EqualTo(new[] { 1, 1 }));
            Assert.That(saved.CaseCount, Is.EqualTo(1), "the parts sum to 2 and the whole is 1");
        });
    }

    [Test]
    public async Task Sections_Should_SurviveASaveAndAReload_When_ASectionIsEmpty()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("sections", new[] { PlanBodies.Section("Nobody has filled this in", [], [], []) });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);
        var reread = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        Assert.That(saved.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Nobody has filled this in" }));
        Assert.Multiple(() =>
        {
            Assert.That(saved.Sections[0].CaseCount, Is.Zero);
            Assert.That(reread.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Nobody has filled this in" }), "a row, not an echo");
        });
    }

    [Test]
    public async Task Sections_Should_Answer400_When_TwoShareAName()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With(
            "sections",
            new[]
            {
                PlanBodies.Section("Edit", [content.PaymentsCase], [], []),
                PlanBodies.Section("Edit", [], [content.Payments], []),
            });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "the name is the section's identity: " + refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("sections"));
        Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Sections_Should_Answer400_When_ASectionNamesASiblingProjectsCase()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("sections", new[] { PlanBodies.Section("Create an object", [content.MobileCase], [], []) });

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, body, null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseIds"));
            Assert.That(ApiClient.Body(refused), Does.Not.Contain(content.MobileCase.ToString("D")));
            Assert.That(await PlanRows.ScopeItemCountAsync(world.Acme, plan, Cancellation), Is.Zero);
        });
    }

    [Test]
    public async Task Sections_Should_Survive_When_ARenameLeavesThemOut()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("sections", new[] { PlanBodies.Section("Navigation", [content.PaymentsCase], [], []) });
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        var renamed = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(renamed.Sections.Select(section => section.Name), Is.EqualTo(new[] { "Navigation" }));
    }

    [Test]
    public async Task Sections_Should_TakeTheirReferencesWithThem_When_AnEmptyListIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("sections", new[] { PlanBodies.Section("Navigation", [content.PaymentsCase], [], []) });
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);
        var cleared = PlanBodies.Named("Release 4.3").With("sections", Array.Empty<CaseBody>());

        var emptied = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, cleared, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(emptied.Sections, Is.Empty);
            Assert.That(emptied.CaseCount, Is.Zero, "not quietly moved into the unsectioned group");
        });
    }

    [Test]
    public async Task Sections_Should_WriteAVersion_When_ACaseIsMovedIntoOne()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [], [content.PaymentsCase]);
        var created = await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation);
        var body = PlanBodies.Named("Release 4.3")
            .With("caseIds", Array.Empty<Guid>())
            .With("sections", new[] { PlanBodies.Section("Create an object", [content.PaymentsCase], [], []) });

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(created, Is.EqualTo(new[] { 1 }));
        Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public async Task Prose_Should_BeStoredAndServed_When_BothTextsAreSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3")
            .With("scopeText", "Payments, refunds and the settlement report.")
            .With("outOfScopeText", "Anything behind the partner feature flag.");

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(saved.ScopeText, Is.EqualTo("Payments, refunds and the settlement report."));
            Assert.That(saved.OutOfScopeText, Is.EqualTo("Anything behind the partner feature flag."));
        });
    }

    [Test]
    public async Task Prose_Should_BeCleared_When_NullIsSent()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var written = PlanBodies.Named("Release 4.3").With("scopeText", "Something somebody wrote.");
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, written, null, HttpStatusCode.OK, Cancellation);
        var cleared = PlanBodies.Named("Release 4.3").With("scopeText", null);

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, cleared, null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.ScopeText, Is.Null, "a scalar null clears, unlike a list left out");
    }

    [Test]
    public async Task Prose_Should_WriteNoVersion_When_ItIsEdited()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var created = await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation);
        var body = PlanBodies.Named("Release 4.3")
            .With("scopeText", "Rewritten from scratch, twice, at length.")
            .With("outOfScopeText", "And this too.");

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(created, Is.EqualTo(new[] { 1 }));
        Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1 }), "a version pins what will be run");
    }

    [Test]
    public async Task Prose_Should_BeAbsent_When_ItIsBlank()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("Release 4.3").With("outOfScopeText", "   ");

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.OutOfScopeText, Is.Null);
    }

    [Test]
    public async Task Versioning_Should_WriteVersion1WithTheScope_When_APlanIsCreated()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1 }));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "current_version_no", Cancellation), Is.EqualTo("1"));
            Assert.That(await PlanRows.SnapshotAsync(world.Acme, plan, 1, Cancellation), Does.Contain(content.Payments.ToString("D")));
        });
    }

    [Test]
    public async Task Versioning_Should_WriteVersion2_When_TheScopeChanges()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", new[] { content.Payments, content.Login });

        var saved = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(saved.CurrentVersionNo, Is.EqualTo(2));
            Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(await PlanRows.SnapshotAsync(world.Acme, plan, 2, Cancellation), Does.Contain(content.Login.ToString("D")));
        });
    }

    [Test]
    public async Task Versioning_Should_WriteNoVersion_When_ThePlanIsRenamed()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var body = PlanBodies.Named("Release 4.4").With("description", "A new description");

        var renamed = await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(renamed.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1 }));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.4"));
        });
    }

    [Test]
    public async Task Versioning_Should_WriteNothingTheSecondTime_When_TheSameScopeIsSavedTwice()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", new[] { content.Login });

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public async Task Versioning_Should_WriteAVersionForEach_When_TheMilestoneThenTheCriteriaChange()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var milestone = PlanBodies.Named("Release 4.3").With("milestoneName", "GA").With("milestoneDate", "2026-09-01");
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, milestone, null, HttpStatusCode.OK, Cancellation);
        var afterMilestone = await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation);
        var criteria = milestone.Copy().With("exitCriteria", new[] { PlanBodies.Criterion("pass_rate", ">=", 95, null) });

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, criteria, null, HttpStatusCode.OK, Cancellation);

        Assert.That(afterMilestone, Is.EqualTo(new[] { 1, 2 }));
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(await PlanRows.SnapshotAsync(world.Acme, plan, 3, Cancellation), Does.Contain("pass_rate"));
        });
    }

    [Test]
    public async Task Versioning_Should_WriteNoVersion_When_ThePlanIsSubmittedAndApproved()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);

        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.IN_REVIEW);
        await flow.MoveAsync(lead, world.Banking, plan, PlanStatusInputStatus.APPROVED);

        Assert.That(await PlanRows.VersionNumbersAsync(world.Acme, plan, Cancellation), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task Versioning_Should_AuditThatTheScopeStayed_When_OnlyTheNameChanges()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), null, HttpStatusCode.OK, Cancellation);

        var rows = await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EqualTo(new[] { "plan.updated" }));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Change("scopeChanged"), Is.EqualTo("false"));
            Assert.That(rows[0].Change("versionNo"), Is.EqualTo("1"));
        });
    }

    [Test]
    public async Task Versioning_Should_AuditThatTheScopeMoved_When_ASuiteIsSwapped()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3", [content.Payments]);
        var mark = await PlanRows.AuditMarkAsync(world.Acme, Cancellation);
        var body = PlanBodies.Named("Release 4.3").With("suiteIds", new[] { content.Login });

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        var rows = await PlanRows.AuditSinceAsync(world.Acme, mark, Cancellation);
        Assert.That(rows.Select(row => row.Action), Is.EqualTo(new[] { "plan.updated" }));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].Change("scopeChanged"), Is.EqualTo("true"));
            Assert.That(rows[0].Change("versionNo"), Is.EqualTo("2"));
        });
    }

    [Test]
    public async Task Preconditions_Should_Save_When_IfMatchIsTheCurrentLockVersion()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var read = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);

        var saved = await Api.Plans(lead).UpdateJsonAsync(
            world.Banking, plan, PlanBodies.Named("Release 4.4"), $"{read.LockVersion}", HttpStatusCode.OK, Cancellation);

        Assert.That(saved.Name, Is.EqualTo("Release 4.4"));
    }

    [Test]
    public async Task Preconditions_Should_Answer409AndWriteNothing_When_IfMatchIsStale()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var read = await Api.Plans(lead).GetAsync(world.Banking, plan, Cancellation);
        await Api.Plans(lead).UpdateJsonAsync(
            world.Banking, plan, PlanBodies.Named("Release 4.4"), $"{read.LockVersion}", HttpStatusCode.OK, Cancellation);

        var stale = await Api.Plans(lead).UpdateJsonRawAsync(
            world.Banking, plan, PlanBodies.Named("Release 4.5"), $"{read.LockVersion}", Cancellation);

        Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), stale.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(stale).Detail, Does.Contain("Reload"), "a lost update says reload and reapply");
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.4"));
        });
    }

    [Test]
    public async Task Preconditions_Should_Answer400OnTheHeader_When_IfMatchIsNotANumber()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, PlanBodies.Named("Release 4.4"), "not-a-number", Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("If-Match"));
    }

    [Test]
    public async Task Preconditions_Should_Answer400OnNameAndKeepTheOldOne_When_TheNameIsBlank()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");

        var refused = await Api.Plans(lead).UpdateJsonRawAsync(world.Banking, plan, PlanBodies.Named("   "), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("name"));
        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.3"));
    }

    [Test]
    public async Task Preconditions_Should_TrimTheName_When_ItCarriesSpaces()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var body = PlanBodies.Named("  Release 4.4  ").With("description", "Quarterly regression");

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, body, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "name", Cancellation), Is.EqualTo("Release 4.4"));
            Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "description", Cancellation), Is.EqualTo("Quarterly regression"));
        });
    }

    [Test]
    public async Task Preconditions_Should_ClearTheDescription_When_ItIsSentAsNull()
    {
        var plan = await flow.PlanAsync(lead, world.Banking, "Release 4.3");
        var written = PlanBodies.Named("Release 4.4").With("description", "Quarterly regression");
        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, written, null, HttpStatusCode.OK, Cancellation);
        var cleared = PlanBodies.Named("Release 4.4").With("description", null);

        await Api.Plans(lead).UpdateJsonAsync(world.Banking, plan, cleared, null, HttpStatusCode.OK, Cancellation);

        Assert.That(await PlanRows.ColumnAsync(world.Acme, plan, "description", Cancellation), Is.Null);
    }
}
