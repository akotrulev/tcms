using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/cases/{caseId}</c> — one whole case, behind two path gates. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseDetailEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>TheCase_</c>, <c>Steps_</c>, <c>Conditions_</c>, <c>Automation_</c>, <c>Access_</c>, <c>Flake_</c>), a partial class: the case, the steps and the
/// automation tags here, <c>Conditions_</c> in <c>.Conditions</c>, and <c>Access_</c> with <c>Flake_</c> in <c>.Access</c>.
/// </summary>
/// <remarks>
/// <para>
/// The failures the Java class exists to catch, and only one of them is loud: a case served through the wrong project's path (the
/// caller holds a grant on the project in the path and none on the project the case is in, a lookup by case id alone hands over
/// its full text, and every cross-company test still passes); an inherited condition rendered as the case's own, which is then
/// "fixed" locally and lands on two hundred cases; an opted-out or retired condition still in the checklist; and preconditions
/// and postconditions deduped together, which drops the second action of a <c>BOTH</c> library entry.
/// </para>
/// <para>
/// The fixture is deliberately hostile (<see cref="CaseDetailSeeder"/>); the three-deep suite chain of the Java's first version
/// is one suite since a suite became flat (§98), so every attachment hangs off the case's own suite and the between-suite
/// ordering rule is gone with the chain. Not ported: <c>theExclusionLivesInThePredicate</c> asserts the Java repository query
/// <c>CaseConditionRepository.findForCase</c>, which has no HTTP shape; its observable — an inline attachment is not served — is
/// <see cref="Conditions_Should_LeaveOutAnInlineAttachment_When_ItHasNoTitleToServe"/>, and the query itself is B3's unit test.
/// Not in the Java class and added here: the anonymous <c>401</c>.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class CaseDetailEndpointTests : BothBackendsTest
{
    private CaseDetailWorld world = null!;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseDetailSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        admin = await IssuedSessionAsync(world.Admin, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task TheCase_Should_ServeTheSummaryHalf_When_TheCaseIsRead()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Deserialize<TestCase>(response);
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).Names(),
                Is.SupersetOf(new[]
                {
                    "id", "key", "keySeq", "title", "suiteId", "suiteName", "priority", "lifecycleStatus", "automationStatus", "stepFormat", "owner",
                    "features", "tags", "healthSignals", "updatedAt",
                }),
                "TestCase is allOf [TestCaseSummary, …]: the detail owes every field the grid owes");
            Assert.That(body.Key, Is.EqualTo("TC-1"));
            Assert.That(body.KeySeq, Is.EqualTo(1));
            Assert.That(body.Title, Is.EqualTo("Full refund to card"));
            Assert.That(body.SuiteId, Is.EqualTo(world.Partial));
            Assert.That(body.SuiteName, Is.EqualTo("Partial refunds"));
            Assert.That(body.Priority, Is.EqualTo(Priority.CRITICAL));
            Assert.That(body.StepFormat, Is.EqualTo(StepFormat.STRUCTURED));
        });
    }

    [Test]
    public async Task TheCase_Should_NameTheOwnerThroughThisCompanysMembership_When_TheCaseIsRead()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Owner!.DisplayName, Is.EqualTo("L. Lead of Acme"), "the same person is labelled separately per client; the canonical name is the fallback for someone offboarded");
            Assert.That(body.Owner.Id, Is.EqualTo(world.Lead));
        });
    }

    [Test]
    public async Task TheCase_Should_CarryEveryAuthoredField_When_TheCaseIsRead()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Description, Is.EqualTo("Refunds the whole captured amount to the original card."));
            Assert.That(body.Objective, Is.EqualTo("Prove a merchant can recover funds without manual intervention."));
            Assert.That(body.ExpectedOutcome, Is.EqualTo("The payment reaches REFUNDED and the refundable balance is zero."));
            Assert.That(body.Severity, Is.EqualTo(Priority.HIGH));
            Assert.That(body.EstimatedDurationSec, Is.EqualTo(240));
            Assert.That(body.AutomationKey, Is.EqualTo("com.example.payments.RefundIT#fullRefund"));
            Assert.That(body.CurrentVersionNo, Is.EqualTo(7));
            Assert.That(body.LockVersion, Is.EqualTo(3));
        });
    }

    [Test]
    public async Task TheCase_Should_ServeNullSeverityNotThePriority_When_NobodySetOne()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["bare"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Deserialize<TestCase>(response);
        Assert.Multiple(() =>
        {
            Assert.That(body.Priority, Is.EqualTo(Priority.MEDIUM));
            Assert.That(body.Severity, Is.Null, "priority is NOT NULL DEFAULT 'MEDIUM' and severity has no default: copying priority across would put a judgement on the wire nobody made");
            Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("severity"));
        });
    }

    [Test]
    public async Task TheCase_Should_AnswerOkWithNullsAndEmptyArrays_When_NothingIsAuthoredBeyondTheTitle()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["bare"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Objective, Is.Null);
            Assert.That(body.AutomationKey, Is.Null);
            Assert.That(body.EstimatedDurationSec, Is.Null);
            Assert.That(body.Owner, Is.Null);
            Assert.That(body.Steps, Is.Empty.And.Not.Null, "the empty states the SPA has are written for an empty list, not for a missing key");
            Assert.That(body.AutomationTags, Is.Empty.And.Not.Null);
            Assert.That(body.Preconditions, Is.Empty.And.Not.Null);
            Assert.That(body.Postconditions, Is.Empty.And.Not.Null);
        });
    }

    [Test]
    public async Task TheCase_Should_ServeTheVersionAndTheLockCounterAsDifferentNumbers_When_TheCaseIsRead()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.CurrentVersionNo, Is.EqualTo(7), "the authored version a run pins");
            Assert.That(body.LockVersion, Is.EqualTo(3), "the write counter the SPA sends back so a concurrent edit is a 409");
        });
    }

    [Test]
    public async Task TheCase_Should_NeverExposeCompanyOrProjectIds_When_TheCaseIsRead()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).Names(), Does.Not.Contain("companyId").And.Not.Contain("projectId"));
    }

    [Test]
    public async Task TheCase_Should_ResolveWithNoFolderName_When_ItsFolderIsSoftDeleted()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["orphan"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.SuiteId, Is.EqualTo(world.RetiredSuite));
            Assert.That(body.SuiteName, Is.EqualTo(string.Empty), "reachable by a bookmarked link and nothing else: a folder this endpoint could not resolve is not one it should name");
        });
    }

    [Test]
    public async Task Steps_Should_ComeBackInPositionOrder_When_TheyWereWrittenInAnotherOrder()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(
            body.Steps.Select(step => step.Action),
            Is.EqualTo(new[] { "Open the settled payment", "Request a full refund", "Confirm the balance is zero" }),
            "written 3, 1, 2 so a query with no ORDER BY comes back wrong rather than right by luck");
    }

    [Test]
    public async Task Steps_Should_CarryTheirOwnStableId_When_TheyAreRead()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Steps[0].Id, Is.EqualTo(world.FirstStepOfFull), "step_result keys the step id: a client keying on the position reattributes every screenshot on the first reorder");
            Assert.That(body.Steps[0].Position, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Steps_Should_ServeEveryRequiredFieldAndTheOptionalOnes_When_AStepIsRead()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var first = ApiClient.Deserialize<TestCase>(response).Steps[0];
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).NamesOfElementAt("steps", 0), Is.SupersetOf(new[] { "id", "position", "action" }), "TestStep's required fields per openapi.yaml");
            Assert.That(first.TestData, Is.EqualTo("card ending 4242"));
            Assert.That(first.ExpectedResult, Is.EqualTo("The payment is listed as settled"));
        });
    }

    [Test]
    public async Task Steps_Should_CarryNoKeyword_When_TheCaseIsStructured()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.Steps.Select(step => step.Keyword), Has.All.Null, "the absence is the format: defaulting to GIVEN would turn every structured case into a malformed Gherkin one");
    }

    [Test]
    public async Task Steps_Should_ServeRowsAndNoGherkinSource_When_AGherkinCaseHasRows()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["gherkin"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.StepFormat, Is.EqualTo(StepFormat.GHERKIN));
            Assert.That(body.Steps.Select(step => step.Keyword), Is.EqualTo(new StepKeyword?[] { StepKeyword.GIVEN, StepKeyword.WHEN, StepKeyword.THEN }));
            Assert.That(
                DeprecatedFields.GherkinSourceOf(body),
                Is.Null,
                "the row still holds the blob: the suppression is the behaviour, since serving both puts one procedure on the screen twice and the two disagree on the first edit");
        });
    }

    [Test]
    public async Task Steps_Should_StillServeTheBlob_When_ACaseHasNoRowsYet()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["legacy"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Steps, Is.Empty);
            Assert.That(
                DeprecatedFields.GherkinSourceOf(body),
                Does.StartWith("Feature: Refunds"),
                "this procedure exists nowhere else: suppressing it would silently empty every unmigrated Gherkin case on upgrade");
        });
    }

    [Test]
    public async Task Steps_Should_ServeNullGherkinSourceNotAnEmptyString_When_TheCaseIsStructured()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(DeprecatedFields.GherkinSourceOf(body), Is.Null, "an empty string would render as a Gherkin block containing nothing");
    }

    [Test]
    public async Task Steps_Should_ServeDocStringAndDataTableAndNullThemWhenUnset_When_AStepCarriesABlockArgument()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["gherkin"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var steps = ApiClient.Deserialize<TestCase>(response).Steps;
        Assert.Multiple(() =>
        {
            Assert.That(steps[0].DocString, Is.EqualTo("the payment was settled at 10.01 EUR"));
            Assert.That(steps[1].DataTable![1][1], Is.EqualTo("5.01"));
            Assert.That(steps[2].DocString, Is.Null);
            Assert.That(steps[2].DataTable, Is.Null);
            Assert.That(
                new ServedJson(response.Content!).NullNamesOfElementAt("steps", 2),
                Is.SupersetOf(new[] { "docString", "dataTable" }),
                "the keys are present and null: a consumer must be able to clear its own field rather than leave the previous step's table behind");
        });
    }

    [Test]
    public async Task Steps_Should_ServeImportedFromAsNull_When_NothingWritesIt()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.ImportedFrom, Is.Null);
    }

    [Test]
    public async Task Automation_Should_SortTheTags_When_TheyWereWrittenOutOfOrder()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.AutomationTags, Is.EqualTo(new[] { "@regression", "@smoke" }), "no authored order exists, since selection tags are a set: a fixed order stops a case's chips reshuffling between reads");
    }

    [Test]
    public async Task Automation_Should_KeepSelectionTagsAndOrganisationalTagsApart_When_BothAreServed()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.AutomationTags, Is.EqualTo(new[] { "@regression", "@smoke" }));
            Assert.That(body.Tags, Is.EqualTo(new[] { "release-4.2" }), "merged, the first sprint label somebody adds would change what CI executes");
        });
    }

    [Test]
    public async Task Automation_Should_CarryTheReasonTheConstraintForced_When_ACaseIsNotAutomatable()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["gherkin"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.AutomationStatus, Is.EqualTo(AutomationStatus.NOT_AUTOMATABLE));
            Assert.That(body.NotAutomatableReason, Is.EqualTo("Requires a bank sandbox submission that cannot be triggered."));
        });
    }
}
