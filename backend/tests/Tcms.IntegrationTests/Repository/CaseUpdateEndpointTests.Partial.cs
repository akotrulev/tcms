using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <remarks>
/// B1 and B2 — what a body that does not mention a field means. Until B1 the endpoint could not tell an absent field from an
/// explicit <c>null</c>, so it read both as "clear it": every other test here sends the whole editable set, as the SPA does, so the
/// suite was green against an endpoint on which <c>{"title": "x"}</c> renamed a case, emptied four columns, deleted all three steps and
/// answered 200. That is why the first test asserts on the fields it did not send.
/// </remarks>
public sealed partial class CaseUpdateEndpointTests
{
    private async Task<RestSharp.RestResponse> PatchAsync(string token, Guid caseId, CaseBody body) =>
        await Api.Cases(token).UpdateJsonRawAsync(world.Banking, caseId, body, null, Cancellation);

    [Test]
    public async Task Partial_Should_RenameAndTouchNothingElse_When_TheBodyCarriesOnlyATitle()
    {
        // The stored case first, so the assertions below are against values that were really there rather than nulls that were always
        // null.
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Before"), null, HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "objective", Cancellation), Is.Not.Null);

        var response = await PatchAsync(lead, Full, CaseBody.Delta("Renamed by a delta"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a delta must be accepted: " + response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Renamed by a delta"));
            Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "objective", Cancellation), Is.EqualTo("Prove a merchant can recover funds."));
            Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "description", Cancellation), Is.EqualTo("Refunds the whole captured amount."));
            Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "expected_outcome", Cancellation), Is.EqualTo("The payment reaches REFUNDED."));
            Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "estimated_duration_sec", Cancellation), Is.EqualTo("240"));
            Assert.That(await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Partial_Should_ClearOnlyThatField_When_ABodyCarriesAnExplicitNull()
    {
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Before"), null, HttpStatusCode.OK, Cancellation);

        var response = await PatchAsync(lead, Full, CaseBody.Delta("Full refund to card").With("objective", null));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.ColumnOfAsync(world.Acme, Full, "objective", Cancellation), Is.Null);
            Assert.That(
                await CaseWrites.ColumnOfAsync(world.Acme, Full, "description", Cancellation),
                Is.EqualTo("Refunds the whole captured amount."),
                "a rule that cleared everything the body did not carry would pass the line above and be the defect this group exists for");
        });
    }

    [Test]
    public async Task Partial_Should_ChangeNothingAndWriteNoVersion_When_TheBodyCarriesOnlyTheRequiredFour()
    {
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Before"), null, HttpStatusCode.OK, Cancellation);
        var versionsBefore = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation)).Count;

        var response = await PatchAsync(lead, Full, CaseBody.Delta("Before"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Before"));
            Assert.That(
                await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation),
                Has.Count.EqualTo(versionsBefore),
                "the hash is over the whole case, so a version row here would mean the overlay rebuilt the case as something else");
        });
    }

    [Test]
    public async Task Partial_Should_KeepTheProcedure_When_StepsAreAbsentAndRefuseStepsEmptyOnAWrittenCase()
    {
        var kept = await PatchAsync(lead, Full, CaseBody.Delta("Still has its steps"));
        Assert.That(kept.StatusCode, Is.EqualTo(HttpStatusCode.OK), kept.Content);
        Assert.That(await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(3));

        // The one thing B2 did not relax: asking to delete a procedure that exists.
        var refused = await PatchAsync(lead, Full, CaseBody.Delta("Full refund to card").With("steps", Array.Empty<CaseBody>()));

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.ErrorFields(refused), Does.Contain("steps"));
    }

    [Test]
    public async Task Partial_Should_SaveAStubAsItIs_When_ACaseHasNoProcedure()
    {
        // §200 made a stepless case a legal stored row on the create path and the update path refused it, so GET then PATCH unchanged
        // was a 400 about steps nobody had written yet.
        var stub = world.Cases["stub"];

        var response = await PatchAsync(lead, stub, CaseBody.Delta("A case somebody renamed"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a stub must round-trip: " + response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, stub, Cancellation), Is.EqualTo("A case somebody renamed"));
            Assert.That(await CaseWrites.StepsOfAsync(world.Acme, stub, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Partial_Should_KeepTheStepsAndRefuseEmptyingThem_When_AStubIsGivenAProcedure()
    {
        // The funnel, still standing where it matters: once a case says how it is run, the endpoint stops accepting a body that would
        // unsay it.
        var stub = world.Cases["stub"];
        var written = CaseBody.Delta("A case somebody started").With("steps", new[] { CaseBody.Step(null, "Open the screen") });
        var emptied = CaseBody.Delta("A case somebody started").With("steps", Array.Empty<CaseBody>());

        var first = await PatchAsync(lead, stub, written);
        var second = await PatchAsync(lead, stub, emptied);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), second.Content);
    }

    [Test]
    public async Task Partial_Should_AcceptTheStoredOwnerEchoed_When_ARoundTripSendsItBack()
    {
        // What GET /cases/{id} serves for this case. A round trip that sent it back used to be refused for a field it had not touched.
        var response = await PatchAsync(lead, Full, CaseBody.Delta("Renamed with the owner echoed").With("ownerId", world.Lead.ToString("D")));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "an echoed owner must not be a refusal: " + response.Content);
        Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Renamed with the owner echoed"));
    }

    [Test]
    public async Task Partial_Should_StillRefuseADifferentOwner_When_NoPathWritesThatColumn()
    {
        var response = await PatchAsync(lead, Full, CaseBody.Delta("Full refund to card").With("ownerId", world.Engineer.ToString("D")));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("ownerId"));
    }

    [Test]
    public async Task Partial_Should_AcceptEchoedAutomationTagsInAnyOrderAndRefuseANewOne_When_TheyAreSent()
    {
        // Reversed on purpose: case_automation_tag is a set with a unique key, so a caller who sorted the read differently has still
        // changed nothing.
        var echoed = await PatchAsync(lead, Full, CaseBody.Delta("Full refund to card").With("automationTags", new[] { "@regression", "@smoke" }));
        var added = await PatchAsync(
            lead, Full, CaseBody.Delta("Full refund to card").With("automationTags", new[] { "@smoke", "@regression", "@nightly" }));

        Assert.That(echoed.StatusCode, Is.EqualTo(HttpStatusCode.OK), echoed.Content);
        Assert.That(added.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), added.Content);
        Assert.That(ApiClient.ErrorFields(added), Does.Contain("automationTags"));
    }

    [Test]
    public async Task Partial_Should_AnswerThisApisProblemKeyedOnBody_When_TheBodyIsNotACase()
    {
        // The binding moved into the controller when the body started being read twice, so the 400 the message converter used to raise
        // is now this endpoint's to answer. A body whose enum member does not exist is the cheapest way to reach it.
        var response = await PatchAsync(lead, Full, CaseBody.Delta("Full refund to card").With("priority", "URGENTISSIMO"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "body"), Is.EqualTo(new[] { "The request body could not be read as a test case." }));
    }

    [Test]
    public async Task Refused_Should_AnswerEachUnsupportedFieldOnItsOwnName_When_ItIsSent()
    {
        // Accepting and ignoring them is a save that reports success and discards what the user typed. automationTags STAYS refused,
        // and its staying is the point: it is a different table and a different job — CI selection tags (§6c) — so accepting `tags` is
        // not a reason to accept it.
        var values = new (string Field, object Value)[]
        {
            ("ownerId", world.Engineer.ToString("D")),
            ("automationTags", new[] { "@smoke" }),
            ("preconditions", new[] { new CaseBody().With("conditionId", Ids.NewId().ToString("D")) }),
            ("postconditions", new[] { new CaseBody().With("inlineBody", new[] { "Clean up" }) }),
        };

        foreach (var (field, value) in values)
        {
            var response = await PatchAsync(lead, Full, Edit("Renamed").With(field, value));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"{field} must be refused rather than silently dropped: {response.Content}");
            Assert.That(ApiClient.ErrorFields(response), Does.Contain(field), $"the message must land on {field}");
        }
    }

    [Test]
    public async Task Refused_Should_AcceptTheSave_When_TheRefusedFieldsAreOmitted()
    {
        var response = await PatchAsync(lead, Full, Edit("Renamed"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Tags_Should_BeStoredTrimmedAndDeduplicated_When_TheyAreSent()
    {
        var response = await PatchAsync(lead, Full, Edit("Renamed").With("tags", new[] { "regression", "  smoke  ", "regression", "   " }));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        // The blank is dropped rather than refused (the editor's chip input can hold one mid-typing) and the duplicate is collapsed
        // rather than refused, because case_tag's (case_id, tag) key says a tag list is a set.
        Assert.That(await CaseWrites.TagsOfAsync(world.Acme, Full, Cancellation), Is.EquivalentTo(new[] { "regression", "smoke" }));
    }

    [Test]
    public async Task Tags_Should_ClearOnAnEmptyListAndSurviveWhenAbsent_When_TheyAreSavedDifferently()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            world.Banking, Full, Edit("Renamed").With("tags", new[] { "regression" }), null, HttpStatusCode.OK, Cancellation);

        // Absent — the shape every bulk action reconstructs. Reading it as "clear them" would have every MOVE_TO_SUITE quietly strip a
        // case out of every tag-resolved suite it was in.
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed again"), null, HttpStatusCode.OK, Cancellation);
        Assert.That(
            await CaseWrites.TagsOfAsync(world.Acme, Full, Cancellation),
            Is.EqualTo(new[] { "regression" }),
            "a save that never mentions tags must not remove them");

        await Api.Cases(lead).UpdateJsonAsync(
            world.Banking, Full, Edit("Renamed once more").With("tags", Array.Empty<string>()), null, HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.TagsOfAsync(world.Acme, Full, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Tags_Should_WriteNoVersion_When_OnlyTheTagsChange()
    {
        // The slice's one deliberate departure from its plan line, asserted rather than described: tags are not in the content hash,
        // so labelling a case `sprint-42` must not write a version whose diff says nothing about the test having changed.
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);
        var versionsAfterEdit = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation)).Count;

        var response = await PatchAsync(lead, Full, Edit("Renamed").With("tags", new[] { "sprint-42" }));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TagsOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { "sprint-42" }));
            Assert.That(
                await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation),
                Has.Count.EqualTo(versionsAfterEdit),
                "the tag changed and the authored content did not");
        });
    }

    [Test]
    public async Task Tags_Should_RefuseAnOverlongTagNotTruncateIt_When_ItExceedsTheCap()
    {
        // Truncating would be worse than refusing: a shortened tag stops matching the suite tag rule the author wrote it for, and the
        // case vanishes from a collection nobody can see it should be in.
        var response = await PatchAsync(lead, Full, Edit("Renamed").With("tags", new[] { new string('x', 61) }));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("tags"));
            Assert.That(await CaseWrites.TagsOfAsync(world.Acme, Full, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Unfiled_Should_UnfileTheCaseAndServeTwoNulls_When_TheSuiteIdIsNull()
    {
        var response = await PatchAsync(lead, Full, Edit("Renamed").With("suiteId", null));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.SuiteIdOfAsync(world.Acme, Full, Cancellation), Is.Null);
            // Both, not just the id: the contract marks them nullable TOGETHER, and a null id beside a suiteName of "" is the one
            // combination the server must never produce.
            Assert.That(new ServedJson(response.Content!).NullNames(), Is.SupersetOf(new[] { "suiteId", "suiteName" }));
        });
    }

    [Test]
    public async Task Unfiled_Should_StillRefuseASiblingProjectsSuite_When_SuiteIdIsOptional()
    {
        // The check that was always the point of the field, and the one the optional null must not take with it: that id satisfies the
        // foreign key, the company column and RLS, so nothing below the validator would refuse it.
        var response = await PatchAsync(lead, Full, Edit("Renamed").With("suiteId", world.MobileSuite.ToString("D")));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("suiteId"));
            Assert.That(await CaseWrites.SuiteIdOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(world.Refunds));
        });
    }
}
