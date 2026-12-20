using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseUpdateEndpointTests
{
    private static readonly string[] ConditionallyRequired = ["steps", "automationKey", "notAutomatableReason"];

    [Test]
    public async Task Validation_Should_DeclareExactlyWhatTheServerEnforcesAsRequired_When_EachFieldIsDropped()
    {
        // §143's second defect, as a computed check rather than a careful reading: TestCaseInput declared required: [title] from M0
        // while the server refused four, and nothing could see it. Drop each editable field in turn from a payload the server accepts,
        // and whatever it then refuses is what `required` has to say. Each of the conditional three is refused only given a value of
        // another field, so the schema cannot state the obligation without a oneOf: optional on the contract, refused on the server.
        var declared = await ContractSchemas.RequiredOfAsync("TestCaseInput", Cancellation);
        var enforced = new List<string>();

        foreach (var field in Edit("Refund the whole payment").Names.Where(name => !ConditionallyRequired.Contains(name)))
        {
            var response = await Api.Cases(lead).UpdateJsonRawAsync(
                world.Banking, Full, Edit("Refund the whole payment").Without(field), null, Cancellation);

            Assert.That(response.StatusCode, Is.AnyOf(HttpStatusCode.OK, HttpStatusCode.BadRequest), $"without {field}: {response.Content}");
            if (response.StatusCode == HttpStatusCode.BadRequest && ApiClient.FieldErrors(response, field).Count > 0)
            {
                enforced.Add(field);
            }
        }

        Assert.That(enforced, Is.Not.Empty, "the server must refuse SOMETHING, or this test proves nothing");
        Assert.That(
            declared,
            Is.EquivalentTo(enforced),
            "TestCaseInput.required in openapi.yaml must name exactly the fields the server refuses to work without: a field the server "
            + "requires and the contract omits generates clients that cannot write, one the contract requires and the server does not "
            + "makes callers send a value nobody asked for");
    }

    [Test]
    public async Task Validation_Should_RefuseABlankTitleOnTitle_When_TheTitleIsWhitespace()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("   "), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "title"), Does.Contain("Enter a title."));
    }

    [Test]
    public async Task Validation_Should_RefuseAnOverlongTitle_When_ItIsThreeHundredAndOneCharacters()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit(new string('t', 301)), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("title"));
    }

    [Test]
    public async Task Validation_Should_RefuseASuiteOfAnotherProject_When_ACaseCouldVanishFromBothTrees()
    {
        // Unchecked, this moves the case into another project's folder and no read then filters it out of either tree.
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking, Full, Edit("Renamed").With("suiteId", world.MobileSuite.ToString("D")), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
    }

    [Test]
    public async Task Validation_Should_RefuseAnotherClientsSuite_When_ItIsNamed()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking, Full, Edit("Renamed").With("suiteId", world.UmbraSuite.ToString("D")), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    [Test]
    public async Task Validation_Should_MoveTheCase_When_TheSuiteIsAnotherOfItsOwnProject()
    {
        var after = await Api.Cases(lead).UpdateJsonAsync(
            world.Banking, Full, Edit("Renamed").With("suiteId", world.Payments.ToString("D")), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(after.SuiteId, Is.EqualTo(world.Payments));
            Assert.That(after.SuiteName, Is.EqualTo("Payments"));
        });
    }

    [Test]
    public async Task Validation_Should_RefuseAKeywordlessStepOnSteps_When_TheLensIsGherkin()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { CaseBody.GherkinStep(ids.One, "GIVEN", "a captured payment"), CaseBody.Step(ids.Two, "I refund it") });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "steps"), Does.Contain("Step 2 needs a keyword."));
    }

    [Test]
    public async Task Validation_Should_NotRequireAKeyword_When_TheLensIsStructured()
    {
        // The mirror of the arm above, and the one that makes it a LENS rule rather than a global one: same payload, one field
        // different, and it saves.
        var payload = Edit("Renamed").With("steps", new[] { CaseBody.Step(world.Steps.One, "Open the refund screen") });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Validation_Should_RefuseAFirstStepOfAnd_When_TheLensIsGherkin()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { CaseBody.GherkinStep(ids.One, "AND", "a captured payment"), CaseBody.GherkinStep(ids.Two, "THEN", "it is refunded") });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "steps"), Does.Contain("The first step cannot be And/But."));
    }

    [Test]
    public async Task Validation_Should_AllowAndAnywhereButFirst_When_TheLensIsGherkin()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed")
            .With("stepFormat", "GHERKIN")
            .With(
                "steps",
                new[]
                {
                    CaseBody.GherkinStep(ids.One, "GIVEN", "a captured payment"),
                    CaseBody.GherkinStep(ids.Two, "AND", "a refund window that is open"),
                    CaseBody.GherkinStep(ids.Three, "THEN", "it is refunded"),
                });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Validation_Should_RefuseTwoDataSpellingsOnOneStep_When_InEitherLens()
    {
        // Keyed on steps and answered here rather than by ck_test_step_one_data, because a constraint violation reaching the client is a
        // 500 where a form error belongs.
        var twoSpellings = CaseBody.Step(world.Steps.Two, "Enter the full amount")
            .With("testData", "100.00")
            .With("docString", "the whole captured amount");
        var payload = Edit("Renamed").With("steps", new[] { CaseBody.Step(world.Steps.One, "Open it"), twoSpellings });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(
            ApiClient.FieldErrors(response, "steps"),
            Does.Contain("Step 2 has more than one data field — keep test data, a doc string, or a table."));
    }

    [Test]
    public async Task Validation_Should_ReportEveryBrokenStep_When_SeveralAreBroken()
    {
        // A paste of a scenario is how these arrive, so a response naming one fault per round trip makes fixing a ten-row paste ten round
        // trips.
        var ids = world.Steps;
        var payload = Edit("Renamed")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { CaseBody.Step(ids.One, "a captured payment"), CaseBody.Step(ids.Two, "I refund it") });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "steps"), Is.SupersetOf(new[] { "Step 1 needs a keyword.", "Step 2 needs a keyword." }));
    }

    [Test]
    public async Task Validation_Should_IgnoreGherkinSourceNotRefuseIt_When_ABodyCarriesTheRetiredField()
    {
        // The opposite call from ownerId/automationTags: a client written against the pre-§255 shape sends the procedure BOTH ways, so
        // dropping the retired spelling discards nothing the caller did not also send as steps.
        var payload = Edit("Renamed").With("gherkinSource", "Feature: Refunds\n  Scenario: Full\n    Given a payment");

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Validation_Should_RefuseStructuredWithNoStepsOnSteps_When_TheCaseHasSome()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking, Full, Edit("Renamed").With("steps", Array.Empty<CaseBody>()), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("steps"));
    }

    [Test]
    public async Task Validation_Should_RefuseNotAutomatableWithNoReason_When_TheDatabaseCheckWouldAnswer500()
    {
        // ck_not_automatable_reason enforces this in the database. Reaching it means a 500 on a form the user could have been told
        // about, and it is what keeps automation coverage honestly denominated.
        var payload = Edit("Renamed").With("automationStatus", "NOT_AUTOMATABLE").With("notAutomatableReason", null);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("notAutomatableReason"));
    }

    [Test]
    public async Task Validation_Should_RefuseAutomatedWithNoKey_When_ResultsWouldHaveNothingToMatchOn()
    {
        var payload = Edit("Renamed").With("automationStatus", "AUTOMATED").With("automationKey", null);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("automationKey"));
    }

    [Test]
    public async Task Validation_Should_RefuseAKeyAnotherCaseHolds_When_TheCollisionIsInAnotherProject()
    {
        // Company-wide unique (§6c), so the collision does not need to be in the same project. Reaching the constraint means a 500 on a
        // validated form.
        var payload = Edit("Renamed").With("automationStatus", "AUTOMATED").With("automationKey", "com.example.mobile.LoginIT#taken");

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("automationKey"));
    }

    [Test]
    public async Task Validation_Should_NotRejectACaseForItsOwnKey_When_ItResavesIt()
    {
        // Without excluding the case under edit, every second save of an automated case fails.
        var payload = Edit("Renamed").With("automationStatus", "AUTOMATED").With("automationKey", "com.example.payments.RefundIT#fullRefund");

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Validation_Should_RefuseAKeyASoftDeletedCaseHolds_When_TheIndexDoesNotExcludeDeletedRows()
    {
        // The unique index is partial on automation_key IS NOT NULL and does NOT exclude deleted rows. A check that excluded them would
        // pass and the insert would then fail — a validated form that 500s on submit.
        var payload = Edit("Renamed").With("automationStatus", "AUTOMATED").With("automationKey", "com.example.payments.WithdrawnIT#gone");

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("automationKey"));
    }

    [Test]
    public async Task Validation_Should_RefuseANegativeDuration_When_TheEstimateIsBelowZero()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking, Full, Edit("Renamed").With("estimatedDurationSec", -1), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("estimatedDurationSec"));
    }

    [Test]
    public async Task Validation_Should_ReportEveryMessageAtOnce_When_SeveralFieldsAreWrong()
    {
        var payload = Edit("  ")
            .With("automationStatus", "AUTOMATED")
            .With("automationKey", null)
            .With("estimatedDurationSec", -5);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.SupersetOf(new[] { "title", "automationKey", "estimatedDurationSec" }));
    }

    [Test]
    public async Task Validation_Should_StoreAClearedOptionalAsNull_When_ItIsSentBlank()
    {
        // Otherwise "cleared" and "never filled in" are two values that render identically, and the next query looking for unfilled
        // objectives finds half of them.
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking, Full, Edit("Renamed").With("objective", "   "), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("objective"));
    }

    [Test]
    public async Task Validation_Should_WriteNothing_When_ASaveIsRefused()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("  "), null, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Full refund to card"));
            Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Is.Empty);
            Assert.That(await CaseWrites.AuditRowsAsync(world.Acme, Cancellation), Is.Empty);
        });
    }
}
