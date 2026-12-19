using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST /projects/{projectId}/feature-imports</c> — plan, apply, re-import, and what it must not touch. Ported from
/// <c>backend/src/test/java/com/tcms/repository/FeatureImportTest.java</c>, one .NET group of tests per Java nested class (<c>Preview_</c>,
/// <c>Gate_</c>, <c>Apply_</c>). The <c>.feature</c> files are the Java suite's, copied under <c>Repository/Features/import</c>.
/// </summary>
/// <remarks>
/// What the Java class caught: a preview that writes (asserted by row counts on five tables, not by the absence of an id); a re-import that
/// rewrites everything (a version per case and a second copy of every condition on every run); an update that reassigns step ids and takes
/// every <c>step_result</c> with them; an import that eats a human's precondition or postcondition; a 403 where the caller is owed a plan in
/// which every row is refused; and a key spelled by hand, compared against what a Cucumber report resolves to. Each test seeds its own fresh
/// companies, so the counts are the fixture's: two cases (the orphan and the sibling's), five suites, no condition.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
[NonParallelizable]
public sealed class FeatureImportTests : BothBackendsTest
{
    private FeatureImportWorld world = null!;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string libraryless = string.Empty;
    private string noGrant = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheTree()
    {
        world = await new FeatureImportSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        libraryless = await IssuedSessionAsync(world.Libraryless, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
    }

    [TearDown]
    public Task DropTheFixtureRole() => Seed.DropCustomRoleAsync(Crew.Acme, world.LibrarylessRole, Cancellation);

    [Test]
    public async Task Preview_Should_PlanFourCasesThreeSuitesAndFourConditions_When_ThreeFeaturesArePreviewed()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Applied, Is.False);
            Assert.That(plan.Mode, Is.EqualTo(FeatureImportPlanMode.PREVIEW));
            Assert.That(ImportPlanRows.Actions(plan), Is.EqualTo(new[] { ImportRowAction.CREATE, ImportRowAction.CREATE, ImportRowAction.CREATE, ImportRowAction.CREATE }));
            Assert.That(
                ImportPlanRows.Keys(plan),
                Is.EqualTo(new[] { "Orders#Cancel an order", "Orders#Refund an order", "Payments#Pay by card", "Shipping#A large order ships free" }));
            Assert.That(plan.Suites.Select(suite => suite.Name), Is.EqualTo(new[] { "Orders", "Payments", "Shipping" }));
            Assert.That(
                plan.Suites.Select(suite => suite.Action),
                Is.EqualTo(new[] { SuiteActionAction.CREATE, SuiteActionAction.REUSE, SuiteActionAction.CREATE }),
                "Payments already exists in the tree, so it is matched rather than created: an import that created a second one would fork the tree on every run");
            Assert.That(
                plan.Conditions.Select(condition => condition.Title),
                Is.EqualTo(new[] { "Given I am signed in as a customer", "And the catalogue has been loaded", "And my basket is empty", "Given my address is in the EU" }),
                "AM1: one per distinct Background STEP, deduplicated across the request");
            Assert.That(plan.Conditions.Select(condition => condition.Action), Is.All.EqualTo(ConditionActionAction.CREATE));
            Assert.That(plan.Totals.Create, Is.EqualTo(4));
            Assert.That(plan.Totals.Update, Is.Zero);
            Assert.That(plan.Totals.Skip, Is.Zero);
            Assert.That(plan.Totals.Refuse, Is.Zero);
        });
    }

    [Test]
    public async Task Preview_Should_WriteNothingOnFiveTables_When_ThreeFeaturesArePreviewed()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case", Cancellation), Is.EqualTo(2), "the orphan and the sibling project's case are the fixture's, and a preview that wrote would move the number");
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_step", Cancellation), Is.Zero);
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.Zero);
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "case_condition", Cancellation), Is.Zero);
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation), Is.Zero);
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "suite", Cancellation), Is.EqualTo(5), "the five seeded suites and nothing more");
        });
    }

    [Test]
    public async Task Preview_Should_ListEachRowsPreconditionsInBackgroundOrder_When_FeaturesHaveBackgrounds()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("orders", "rules"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                ImportPlanRows.For(plan, "Orders#Cancel an order").Preconditions,
                Is.EqualTo(new[] { "Given I am signed in as a customer", "And the catalogue has been loaded", "And my basket is empty" }));
            Assert.That(
                ImportPlanRows.For(plan, "Shipping#A large order ships free").Preconditions,
                Is.EqualTo(new[] { "Given I am signed in as a customer", "Given my address is in the EU" }),
                "the Rule's own Background follows the feature's");
        });
    }

    [Test]
    public async Task Preview_Should_PlanOneRefusedRowWithTheParsersLine_When_AFileDoesNotParse()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("broken"), HttpStatusCode.OK, Cancellation);

        Assert.That(plan.Scenarios, Has.Count.EqualTo(1));
        var row = plan.Scenarios[0];
        Assert.Multiple(() =>
        {
            Assert.That(row.Action, Is.EqualTo(ImportRowAction.REFUSE));
            Assert.That(row.Scenario, Is.Null);
            Assert.That(row.Line, Is.Null);
            Assert.That(row.Reason, Does.Match(@"^Line \d+.*"), "the line is the whole value of the sentence: without it the caller has a file name");
        });
    }

    [Test]
    public async Task Preview_Should_RefuseOnlyTheOutlinesRow_When_ASiblingScenarioStillImports()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("outline"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.Actions(plan), Is.EqualTo(new[] { ImportRowAction.CREATE, ImportRowAction.REFUSE }));
            Assert.That(ImportPlanRows.For(plan, "Discounts#Tiered discounts").Reason, Is.EqualTo("Scenario Outline is not supported yet"));
            Assert.That(plan.Totals.Create, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Preview_Should_RefuseTheWholeFile_When_TheFeatureHasNoName()
    {
        var body = ImportBodies.Request("PREVIEW", "SKIP", null, [ImportBodies.File("empty.feature", "# nothing here\n")]);

        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, body, HttpStatusCode.OK, Cancellation);

        Assert.That(plan.Scenarios, Has.Count.EqualTo(1));
        Assert.That(plan.Scenarios[0].Reason, Is.EqualTo("Feature has no name"));
    }

    [Test]
    public async Task Preview_Should_RefuseTheRowsAndNameBothKeys_When_TwoSuitesShareOneName()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("twins"), HttpStatusCode.OK, Cancellation);

        const string Expected = "two suites are named 'Twins' (TS-2, TS-3) — pass suiteId";
        Assert.Multiple(() =>
        {
            Assert.That(plan.Suites.Select(suite => suite.Reason), Is.EqualTo(new[] { Expected }));
            Assert.That(ImportPlanRows.For(plan, "Twins#Two suites answer to this name").Reason, Is.EqualTo(Expected));
        });
    }

    [Test]
    public async Task Preview_Should_RefuseNamingTheCaseAndTheProject_When_TheKeyIsHeldInASiblingProject()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Preview("sibling"), HttpStatusCode.OK, Cancellation);

        Assert.That(
            ImportPlanRows.For(plan, "Sibling#Taken").Reason,
            Is.EqualTo("automationKey already used by TC-901 in project FPAY"),
            "row-level security scopes to the company, so the key is visible and the insert would fail: one refusal beats a 409 that rolls back forty files");
    }

    [Test]
    public async Task Preview_Should_FileEverythingAndMatchNoSuite_When_ASuiteIdIsGiven()
    {
        var body = ImportBodies.Request("PREVIEW", "SKIP", world.TargetSuite, [ImportBodies.Feature("orders"), ImportBodies.Feature("payments")]);

        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, body, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(plan.Suites, Is.Empty);
            Assert.That(ImportPlanRows.Actions(plan), Is.All.EqualTo(ImportRowAction.CREATE));
        });
    }

    [Test]
    public async Task Preview_Should_ListTheOrphansOfTheTargetSuiteAndNothingElse_When_ASuiteIdIsGiven()
    {
        var body = ImportBodies.Request("PREVIEW", "SKIP", world.PaymentsSuite, [ImportBodies.Feature("payments")]);

        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, body, HttpStatusCode.OK, Cancellation);

        Assert.That(plan.Orphans, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(plan.Orphans[0].AutomationKey, Is.EqualTo("Payments#Retired long ago"));
            Assert.That(plan.Orphans[0].CaseKey, Is.EqualTo("TC-900"));
        });
    }

    [Test]
    public async Task Gate_Should_AnswerAPlanWithEveryRowRefused_When_TheCallerCanOnlyRead()
    {
        var response = await Api.FeatureImports(viewer).ImportRawAsync(Crew.Banking, ImportBodies.Preview("catalogue"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a 403 tells a test engineer nothing about which files they could import: " + response.Content);
        var plan = ApiClient.Deserialize<FeatureImportPlan>(response);
        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.For(plan, "Catalogue#Browse the catalogue").Reason, Is.EqualTo("needs case:create"));
            Assert.That(plan.Totals.Refuse, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Gate_Should_RefuseEachScenarioWithABackground_When_TheCallerLacksLibraryManage()
    {
        var plan = await Api.FeatureImports(libraryless).ImportAsync(Crew.Banking, ImportBodies.Preview("orders", "catalogue"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.For(plan, "Orders#Cancel an order").Reason, Is.EqualTo("needs library:manage for the Background"), "the whole scenario is refused rather than attached without its setup");
            Assert.That(ImportPlanRows.For(plan, "Orders#Refund an order").Reason, Is.EqualTo("needs library:manage for the Background"));
            Assert.That(ImportPlanRows.For(plan, "Catalogue#Browse the catalogue").Action, Is.EqualTo(ImportRowAction.CREATE), "a feature with no Background is untouched by the missing key");
        });
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_AMemberWithNoGrantImports()
    {
        var response = await Api.FeatureImports(noGrant).ImportRawAsync(Crew.Banking, ImportBodies.Preview("catalogue"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "persona 3: not a 403");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheProjectBelongsToAnotherCompany()
    {
        var response = await Api.FeatureImports(lead).ImportRawAsync(Crew.UmbraBanking, ImportBodies.Preview("catalogue"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenImports()
    {
        var response = await Api.FeatureImports(string.Empty).ImportRawAsync(Crew.Banking, ImportBodies.Preview("catalogue"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_Answer400OnFiles_When_TheFileListIsEmpty()
    {
        var response = await Api.FeatureImports(lead).ImportRawAsync(Crew.Banking, ImportBodies.Request("PREVIEW", "SKIP", null, []), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("files"));
    }

    [Test]
    public async Task Gate_Should_Answer400OnSuiteId_When_TheSuiteDoesNotExist()
    {
        var body = ImportBodies.Request("PREVIEW", "SKIP", Ids.NewId(), [ImportBodies.Feature("catalogue")]);

        var response = await Api.FeatureImports(lead).ImportRawAsync(Crew.Banking, body, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
    }

    [Test]
    public async Task Apply_Should_WriteSuitesConditionsAndCasesAndNameEachCase_When_AFolderIsApplied()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(plan.Applied, Is.True);
            Assert.That(ImportPlanRows.Actions(plan), Is.All.EqualTo(ImportRowAction.CREATE));
            Assert.That(plan.Scenarios.Select(row => row.CaseKey), Is.All.Matches(@"^TC-\d+$"));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case", Cancellation), Is.EqualTo(2 + 4));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.EqualTo(4));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "case_condition", Cancellation), Is.EqualTo(9), "one PRE attachment per Background step: 3 + 3 for Orders' two scenarios, 1 for Payments, 2 for Shipping");
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation), Is.EqualTo(4), "a created case with no version is a case whose history starts at 2");
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "suite", Cancellation), Is.EqualTo(7), "Orders and Shipping were created; Payments was reused");
        });
    }

    [Test]
    public async Task Apply_Should_RecordTheProvenanceAndServeItAsImportedFrom_When_AFeatureIsApplied()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);

        var stored = await CaseWrites.ImportedOfAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        var served = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Path, Is.EqualTo("features/orders.feature"));
            Assert.That(stored.Line, Is.EqualTo("12"));
            Assert.That(stored.Source, Does.StartWith("  Scenario: Cancel an order"));
            Assert.That(stored.Source, Does.EndWith("# expected: the order status reads Cancelled"));
            Assert.That(served.ImportedFrom!.Path, Is.EqualTo("features/orders.feature"));
            Assert.That(served.ImportedFrom!.Line, Is.EqualTo(12));
        });
    }

    [Test]
    public async Task Apply_Should_KeepTheDocStringAndTheDataTableAsStepRows_When_AScenarioCarriesBoth()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);

        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Refund an order", Cancellation);
        var refund = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);

        Assert.That(refund.Steps, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(refund.Steps[1].DocString, Is.EqualTo("The parcel arrived damaged on both corners."));
            Assert.That(refund.Steps[2].DataTable![1][0], Is.EqualTo("amount"));
            Assert.That(refund.Steps[2].DataTable![1][1], Is.EqualTo("42.00"));
            Assert.That(refund.StepFormat, Is.EqualTo(StepFormat.GHERKIN));
            Assert.That(refund.AutomationStatus, Is.EqualTo(AutomationStatus.AUTOMATED));
        });
    }

    [Test]
    public async Task Apply_Should_PrefixTheObjectiveWithTheRuleAndAttachItsBackgroundSecond_When_AScenarioIsInARule()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("rules"), HttpStatusCode.OK, Cancellation);

        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Shipping#A large order ships free", Cancellation);
        var shipped = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(shipped.Objective, Does.StartWith("Rule: Free over fifty"));
            Assert.That(shipped.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Given I am signed in as a customer", "Given my address is in the EU" }));
        });
    }

    [Test]
    public async Task Apply_Should_StoreTheKeysACucumberReportResolvesTo_When_ThreeFeaturesAreApplied()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);

        Assert.That(
            await CaseWrites.ImportedAutomationKeysAsync(Crew.Acme, Cancellation),
            Is.EqualTo(new[] { "Orders#Cancel an order", "Orders#Refund an order", "Payments#Pay by card", "Shipping#A large order ships free" }),
            "the same four strings the Java's AutomationKeysTest reads out of a Cucumber report");
    }

    [Test]
    public async Task Apply_Should_WriteNothingAndSaySoRowByRow_When_TheSameFolderIsReplayed()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);
        var versions = await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation);
        var conditions = await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation);

        var replay = await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders", "payments", "rules"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ImportPlanRows.Actions(replay), Is.All.EqualTo(ImportRowAction.SKIP));
            Assert.That(replay.Scenarios.Select(row => row.Reason), Is.All.EqualTo("exists (SKIP)"));
            Assert.That(replay.Conditions.Select(condition => condition.Action), Is.All.EqualTo(ConditionActionAction.UNCHANGED));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation), Is.EqualTo(versions));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.EqualTo(conditions));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case", Cancellation), Is.EqualTo(2 + 4));
        });
    }

    [Test]
    public async Task Apply_Should_SkipAnUnchangedFileAndMintNoVersion_When_TheModeIsUpdate()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var versions = await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.Feature("orders")]), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ImportPlanRows.Actions(replay), Is.All.EqualTo(ImportRowAction.SKIP));
            Assert.That(replay.Scenarios.Select(row => row.Reason), Is.All.EqualTo("unchanged since import"));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case_version", Cancellation), Is.EqualTo(versions));
        });
    }

    [Test]
    public async Task Apply_Should_LetALocalEditSurvive_When_TheFileIsUnchanged()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        await Seed.CaseRenameAsync(Crew.Acme, caseId, "Renamed by a human", Cancellation);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.Feature("orders")]), HttpStatusCode.OK, Cancellation);

        var served = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Action, Is.EqualTo(ImportRowAction.SKIP), "the file is compared with `imported_source`, what the import last wrote, and not with the case as it stands now: the import is not a mirror");
            Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Reason, Is.EqualTo("unchanged since import"));
            Assert.That(served.Title, Is.EqualTo("Renamed by a human"));
        });
    }

    [Test]
    public async Task Apply_Should_OverwriteALocalEdit_When_TheScenarioItselfChanges()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        await Seed.CaseRenameAsync(Crew.Acme, caseId, "Renamed by a human", Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace("The customer changes their mind before dispatch.", "The customer changes their mind before it ships.", StringComparison.Ordinal);

        await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        var served = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);
        Assert.That(served.Title, Is.EqualTo("Cancel an order"), "the scenario's own text moved, so the short-circuit does not fire and the file wins wholesale");
    }

    [Test]
    public async Task Apply_Should_KeepTheIdsOfTheStepsItDidNotChange_When_AnUpdateEditsOne()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        var before = await CaseWrites.StepsOfAsync(Crew.Acme, caseId, Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace("When I cancel it", "When I cancel it from the order page", StringComparison.Ordinal);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        var after = await CaseWrites.StepsOfAsync(Crew.Acme, caseId, Cancellation);
        Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Action, Is.EqualTo(ImportRowAction.UPDATE));
        Assert.That(after, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(after[0].Id, Is.EqualTo(before[0].Id), "the Given keeps its id, and with it every step_result recorded against it");
            Assert.That(after[2].Id, Is.EqualTo(before[2].Id));
            Assert.That(after[1].Id, Is.Not.EqualTo(before[1].Id), "only the edited When is a new row");
        });
    }

    [Test]
    public async Task Apply_Should_NotTouchAnApprovedOrDeprecatedCase_When_TheModeIsUpdate()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        await Seed.CaseLifecycleAsync(Crew.Acme, await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation), "APPROVED", Cancellation);
        await Seed.CaseLifecycleAsync(Crew.Acme, await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Refund an order", Cancellation), "DEPRECATED", Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace("Then the order is cancelled", "Then the order is void", StringComparison.Ordinal);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Reason, Is.EqualTo("approved — not touched by UPDATE"));
            Assert.That(ImportPlanRows.For(replay, "Orders#Refund an order").Reason, Is.EqualTo("deprecated — not touched by UPDATE"));
            Assert.That(ImportPlanRows.Actions(replay), Is.All.EqualTo(ImportRowAction.SKIP));
        });
    }

    [Test]
    public async Task Apply_Should_KeepAHumansPreconditionAndPostcondition_When_TheCaseIsReimported()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        var humanPre = await Seed.LibraryConditionAsync(Crew.Acme, Crew.Banking, "A human attached this", "PRE", "[\"A human attached this\"]", false, Cancellation);
        var humanPost = await Seed.LibraryConditionAsync(Crew.Acme, Crew.Banking, "And this one too", "POST", "[\"And this one too\"]", false, Cancellation);
        await Seed.CaseConditionAsync(Crew.Acme, caseId, "PRE", 3, humanPre, null, Cancellation);
        await Seed.CaseConditionAsync(Crew.Acme, caseId, "POST", 0, humanPost, null, Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace("Then the order is cancelled", "Then the order is void", StringComparison.Ordinal);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        var served = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);
        var expectedPreconditions = new[] { "Given I am signed in as a customer", "And the catalogue has been loaded", "And my basket is empty", "A human attached this" };
        Assert.Multiple(() =>
        {
            Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Action, Is.EqualTo(ImportRowAction.UPDATE));
            Assert.That(served.Preconditions.Select(condition => condition.Title), Is.EqualTo(expectedPreconditions), "the import-owned three, in Background order, THEN the human's");
            Assert.That(served.Postconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "And this one too" }), "POST is never sent by the import, so it cannot have been reordered or dropped");
            Assert.That(ImportPlanRows.For(replay, "Orders#Cancel an order").Preconditions, Is.EqualTo(expectedPreconditions));
        });
    }

    [Test]
    public async Task Apply_Should_DetachARemovedBackgroundStepAndKeepItInTheLibrary_When_TheFileNoLongerHasIt()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace("    And my basket is empty\n", string.Empty, StringComparison.Ordinal);

        await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        var caseId = await CaseWrites.CaseIdOfAutomationKeyAsync(Crew.Acme, "Orders#Cancel an order", Cancellation);
        var served = await Api.Cases(lead).GetAsync(Crew.Banking, caseId, HttpStatusCode.OK, Cancellation);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(served.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Given I am signed in as a customer", "And the catalogue has been loaded" }));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.EqualTo(3), "a human retires a library condition, never an import");
        });
    }

    [Test]
    public async Task Apply_Should_MintNoCondition_When_TheBackgroundIsReordered()
    {
        await Api.FeatureImports(lead).ImportAsync(Crew.Banking, ImportBodies.Apply("orders"), HttpStatusCode.OK, Cancellation);
        var changed = FeatureFixtures.Text("orders").Replace(
            "    And the catalogue has been loaded\n    And my basket is empty\n",
            "    And my basket is empty\n    And the catalogue has been loaded\n",
            StringComparison.Ordinal);

        var replay = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Request("APPLY", "UPDATE", null, [ImportBodies.File("features/orders.feature", changed)]), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(replay.Conditions.Select(condition => condition.Action), Is.All.EqualTo(ConditionActionAction.UNCHANGED), "a positional key would mint two conditions here on every reformat of an automation repository");
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.EqualTo(3));
            Assert.That(
                ImportPlanRows.For(replay, "Orders#Cancel an order").Preconditions,
                Is.EqualTo(new[] { "Given I am signed in as a customer", "And my basket is empty", "And the catalogue has been loaded" }),
                "the attachments are re-ordered, which is the half that does change");
        });
    }

    [Test]
    public async Task Apply_Should_ImportTheRowsBesideARefusedOne_When_FilesRefuseInTheSameRequest()
    {
        var plan = await Api.FeatureImports(lead).ImportAsync(
            Crew.Banking, ImportBodies.Apply("catalogue", "broken", "outline", "twins"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(plan.Totals.Create, Is.EqualTo(2));
            Assert.That(plan.Totals.Refuse, Is.EqualTo(3));
            Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "test_case", Cancellation), Is.EqualTo(2 + 2));
        });
    }
}
