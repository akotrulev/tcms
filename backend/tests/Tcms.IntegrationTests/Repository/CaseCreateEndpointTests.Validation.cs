using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseCreateEndpointTests
{
    [Test]
    public async Task Validation_Should_Answer400OnTitleAndWriteNothing_When_TheTitleIsBlank()
    {
        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("   "), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("title"));
            Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Validation_Should_Answer400OnSuiteIdNot404_When_TheSuiteIsAnotherProjects()
    {
        // The project resolved fine and the caller submitted a value it does not offer, so the message belongs on the picker.
        // Accepting it would put the case in another project's tree, where no read filters it out.
        var response = await Api.Cases(lead).CreateJsonRawAsync(
            world.Banking, CaseBody.NewCase("Misfiled", world.MobileSuite), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
    }

    [Test]
    public async Task Validation_Should_RefuseEachStillRefusedFieldByName_When_ItIsSent()
    {
        // classificationValueIds is accepted now and this random id is refused because the project does not offer it, which is a
        // vocabulary error rather than an unimplemented field; ownerId and automationTags are refused outright.
        var values = new (string Field, object Value)[]
        {
            ("ownerId", world.Engineer.ToString("D")),
            ("classificationValueIds", new[] { Ids.NewId().ToString("D") }),
            ("automationTags", new[] { "nightly" }),
        };
        var refused = new List<string>();

        foreach (var (field, value) in values)
        {
            var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload($"With {field}").With(field, value), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"{field} must be refused, not accepted and dropped: {response.Content}");
            refused.AddRange(ApiClient.ErrorFields(response));
        }

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(refused, Is.EquivalentTo(new[] { "ownerId", "classificationValueIds", "automationTags" }));
            Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Validation_Should_RefuseAnInlineConditionByName_When_PreconditionsCarryOne()
    {
        // Nothing renders an inline attachment, so storing one would be a save that succeeds and a condition the author can never see
        // again.
        var inline = new CaseBody().With("inlineBody", new[] { "Do it by hand" });
        var payload = Payload("With an inline condition").With("preconditions", new[] { inline });

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("preconditions"));
            Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Validation_Should_RefuseAForeignCondition_When_TheConditionIsNotThisProjects()
    {
        var foreign = new CaseBody().With("conditionId", Ids.NewId().ToString("D"));
        var payload = Payload("Reaching across").With("preconditions", new[] { foreign });

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("preconditions"));
    }

    [Test]
    public async Task Validation_Should_RefuseASubmittedStepId_When_ItCanOnlyBeAnotherCasesStep()
    {
        // Adopting it would move that step's identity, and therefore every result recorded against it, onto this brand-new case.
        var payload = Payload("Thief").With("steps", new[] { CaseBody.Step(world.ExistingStep, "Someone else's step") });

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("steps"));
    }

    [Test]
    public async Task Validation_Should_Answer400OnAutomationKeyNot500_When_AnotherCaseHoldsTheKey()
    {
        // The unique index is company-wide and does not exclude soft-deleted rows, so the retired case the fixture seeds still
        // reserves its key. A constraint violation here would be a form that validated and then 500ed on submit.
        var payload = Payload("Duplicate runner")
            .With("automationStatus", "AUTOMATED")
            .With("automationKey", CaseCreateSeeder.TakenAutomationKey);

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("automationKey"));
    }

    [Test]
    public async Task Validation_Should_RefuseAutomated_When_ThereIsNoAutomationKey()
    {
        var payload = Payload("Automated, unnamed").With("automationStatus", "AUTOMATED").With("automationKey", null);

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("automationKey"));
    }

    [Test]
    public async Task Validation_Should_RefuseNotAutomatable_When_ThereIsNoReason()
    {
        var payload = Payload("Impossible").With("automationStatus", "NOT_AUTOMATABLE").With("notAutomatableReason", null);

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("notAutomatableReason"));
    }

    [Test]
    public async Task Validation_Should_StoreBlankOptionalTextAsNull_When_ItIsSent()
    {
        // '' and "never filled in" would otherwise be two values that render identically, so the next query for unfilled objectives
        // finds half of them.
        var payload = Payload("Sparse").With("objective", "  ").With("description", string.Empty);

        await Api.Cases(lead).CreateJsonAsync(world.Banking, payload, null, HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);
        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0].Objective, Is.Null);
    }

    [Test]
    public async Task Deferred_Should_CreateAStubAndStoreNoSteps_When_AStructuredCaseHasNone()
    {
        var response = await Api.Cases(lead).CreateJsonRawAsync(
            world.Banking, Payload("Cover the refund path").With("steps", Array.Empty<CaseBody>()), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(await CaseWrites.StepsOfAsync(world.Acme, ApiClient.Deserialize<TestCase>(response).Id, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Deferred_Should_CreateAStubToo_When_AGherkinCaseHasNoSteps()
    {
        // One lens, one rule (§255): a deferral that held in one lens and not the other would refuse the same act depending on a choice
        // the author has not made yet.
        var payload = Payload("Cover the refund path").With("stepFormat", "GHERKIN").With("steps", Array.Empty<CaseBody>());

        var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(await CaseWrites.StepsOfAsync(world.Acme, ApiClient.Deserialize<TestCase>(response).Id, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Deferred_Should_LeaveTheStubDraft_When_TheProcedureIsDeferred()
    {
        // case_health calls a missing procedure a fault only once a case is APPROVED, so a stub is ordinary work in progress.
        await Api.Cases(lead).CreateJsonAsync(
            world.Banking, Payload("Cover the refund path").With("steps", Array.Empty<CaseBody>()), null, HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.That(rows[0].Lifecycle, Is.EqualTo("DRAFT"));
    }

    [Test]
    public async Task Deferred_Should_RoundTripTheStub_When_ItIsPatchedBackUnchanged()
    {
        // The old rule charged for the round trip: a stub read back and sent again unchanged was a 400 about steps nobody had
        // written, for a caller who had changed nothing. What the server still refuses is steps [] against a case that HAS steps.
        var payload = Payload("Cover the refund path").With("steps", Array.Empty<CaseBody>());
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, payload, null, HttpStatusCode.Created, Cancellation);

        var edited = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, created.Id, payload, null, Cancellation);

        Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a stub must round-trip: " + edited.Content);
    }

    [Test]
    public async Task Deferred_Should_DeclareExactlyWhatCreateEnforcesAsRequired_When_EachFieldIsDropped()
    {
        // TestCaseInput is ONE schema serving two verbs. Drop each editable field in turn from a payload the endpoint accepts: whatever
        // it then refuses is what `required` has to say. It fails in both directions — a rule the contract omits, a claim the server
        // does not make. The two automation fields are conditional on another field's value, and `steps` is deferred outright.
        var declared = await ContractSchemas.RequiredOfAsync("TestCaseInput", Cancellation);
        var enforced = new List<string>();

        foreach (var field in Payload("Refund the whole payment").Names.Where(name => name is not ("automationKey" or "notAutomatableReason")))
        {
            var response = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload("Refund the whole payment").Without(field), null, Cancellation);

            Assert.That(response.StatusCode, Is.AnyOf(HttpStatusCode.Created, HttpStatusCode.BadRequest), $"without {field}: {response.Content}");
            if (response.StatusCode == HttpStatusCode.BadRequest && ApiClient.FieldErrors(response, field).Count > 0)
            {
                enforced.Add(field);
            }
        }

        Assert.That(enforced, Is.Not.Empty, "the server must refuse SOMETHING, or this test proves nothing");
        Assert.That(
            declared,
            Is.EquivalentTo(enforced),
            "TestCaseInput.required must name exactly the fields the CREATE path refuses to work without, not only the fields PATCH does");
    }

    [Test]
    public async Task Deferred_Should_GiveTheStubItsVersionOne_When_TheProcedureIsDeferred()
    {
        // A stub is a case, not a placeholder for one: skipping v1 would give the first REAL save of every plan-authored case a v2 with
        // nothing before it.
        var created = await Api.Cases(lead).CreateJsonAsync(
            world.Banking, Payload("Cover the refund path").With("steps", Array.Empty<CaseBody>()), null, HttpStatusCode.Created, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1 }));
    }
}
