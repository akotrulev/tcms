using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseUpdateEndpointTests
{
    private Task<RestSharp.RestResponse> ClassifyAsync(string token, params Guid[] valueIds) =>
        Api.Cases(token).UpdateJsonRawAsync(
            world.Banking,
            Full,
            Edit("Renamed").With("classificationValueIds", valueIds.Select(id => id.ToString("D")).ToList()),
            null,
            Cancellation);

    /// <summary>
    /// Puts the case in a starting state through the API — except a retired value, which the API deliberately refuses to create: it
    /// can only be assigned by having been assigned before it was retired, so it is written directly, the state being real and
    /// unreachable through any endpoint, which is what makes it the arm most likely to be wrong.
    /// </summary>
    private async Task AssignAsync(params Guid[] valueIds)
    {
        if (valueIds.Contains(world.RetiredFeature))
        {
            foreach (var valueId in valueIds)
            {
                await Seed.CaseClassifiedAsync(world.Acme, Full, valueId, Cancellation);
            }

            return;
        }

        var response = await ClassifyAsync(lead, valueIds);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Classification_Should_StoreAndServeALiveValueOfThisProject_When_ItIsAssigned()
    {
        var response = await ClassifyAsync(lead, world.Cards);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = ApiClient.Deserialize<Tcms.Http.Contract.TestCase>(response);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { world.Cards }));
            Assert.That(served.ClassificationValueIds, Is.EqualTo(new[] { world.Cards }));
            Assert.That(served.Features, Is.EqualTo(new[] { "Cards" }), "the names must agree with the ids on the SAME response: one filter implementation makes that true");
        });
    }

    [Test]
    public async Task Classification_Should_AllowAParentValue_When_NothingRequiresALeaf()
    {
        // The editor claimed for two milestones that a flat select "would let someone set a parent where a leaf is required". No such
        // rule exists in the plan, the ERD, the roles spec or V1 — §6q's descendant rule is about FILTERING.
        var response = await ClassifyAsync(lead, world.Cards);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { world.Cards }));
    }

    [Test]
    public async Task Classification_Should_RefuseASiblingProjectsValue_When_ItPassesEveryDatabaseCheck()
    {
        // The FK accepts it, the company column matches, RLS admits it and V2's trigger is satisfied, so without the vocabulary check it
        // would be STORED, and every later read of this case would resolve a classification through a project the reader holds no
        // grant on.
        var response = await ClassifyAsync(lead, world.MobileOnlyFeature);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("classificationValueIds"));
            Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Classification_Should_RefuseARetiredValue_When_ItIsNewlyAssigned()
    {
        var response = await ClassifyAsync(lead, world.RetiredFeature);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    [Test]
    public async Task Classification_Should_Answer400NotTheForeignKeys500_When_TheValueNamesNothing()
    {
        var response = await ClassifyAsync(lead, Ids.NewId());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("classificationValueIds"));
    }

    [Test]
    public async Task Classification_Should_NotSayWhichOfTheThreeReasonsItWas_When_AValueIsRefused()
    {
        // Retired, another project's, and nonexistent must read identically: telling a caller that an id they may not use nevertheless
        // exists is the inference channel §6t closes.
        var siblings = await ClassifyAsync(lead, world.MobileOnlyFeature);
        var nowhere = await ClassifyAsync(lead, Ids.NewId());

        Assert.That(siblings.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), siblings.Content);
        Assert.That(nowhere.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), nowhere.Content);
        Assert.That(
            ApiClient.FieldErrors(siblings, "classificationValueIds"),
            Is.EqualTo(ApiClient.FieldErrors(nowhere, "classificationValueIds")));
    }

    [Test]
    public async Task Classification_Should_Answer400NotTheTriggersViolation_When_TwoValuesShareASingleDimension()
    {
        var functional = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_type", "Functional", Cancellation);
        var performance = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_type", "Performance", Cancellation);

        var response = await ClassifyAsync(lead, functional, performance);

        // 400 and not 500: V2's trigger raises 23505 for this, and a constraint violation reaching the client is a 500 on a form that
        // has a field to put a sentence on.
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("classificationValueIds"));
            Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Classification_Should_AcceptOneValuePerSingleDimension_When_TwoDifferentOnesAreUsed()
    {
        // The check must count per dimension, not across them: counting globally would refuse a Test Type AND a Test Level together,
        // which is the normal case.
        var functional = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_type", "Functional", Cancellation);
        var api = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_level", "API", Cancellation);

        var response = await ClassifyAsync(lead, functional, api);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EquivalentTo(new[] { functional, api }));
    }

    [Test]
    public async Task Classification_Should_AcceptSeveralValuesOnAMultiDimension_When_FeatureIsTheOneThatMatters()
    {
        var response = await ClassifyAsync(lead, world.Cards, world.CardsThreeDSecure);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EquivalentTo(new[] { world.Cards, world.CardsThreeDSecure }));
    }

    [Test]
    public async Task Classification_Should_RemoveAValue_When_ItIsLeftOutOfThePayload()
    {
        await AssignAsync(world.Cards, world.CardsThreeDSecure);

        var response = await ClassifyAsync(lead, world.Cards);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { world.Cards }));
    }

    [Test]
    public async Task Classification_Should_ClearIt_When_TheArrayIsEmpty()
    {
        await AssignAsync(world.Cards);

        var response = await ClassifyAsync(lead);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Classification_Should_LeaveItAlone_When_TheFieldIsOmitted()
    {
        await AssignAsync(world.Cards);

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { world.Cards }), "absent is not empty");
    }

    [Test]
    public async Task Classification_Should_ReplaceTheValueOnASingleDimension_When_DeletePrecedesInsert()
    {
        var functional = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_type", "Functional", Cancellation);
        var performance = await CaseWrites.CompanyValueIdAsync(world.Acme, "test_type", "Performance", Cancellation);
        await AssignAsync(functional);

        // With the insert flushed first, V2's trigger counts the OUTGOING value as an existing one and refuses the incoming one as a
        // second value on the axis — a 500 on the most ordinary edit there is.
        var response = await ClassifyAsync(lead, performance);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.EqualTo(new[] { performance }));
    }

    [Test]
    public async Task Classification_Should_KeepARetiredValueAlreadyOnTheCase_When_ASaveCannotMentionIt()
    {
        // GET never serves this value, so the client cannot resubmit it — and a reconcile that read "absent" as "delete" would silently
        // discard a classification nobody chose to drop, on the first save of any case carrying one.
        await AssignAsync(world.RetiredFeature, world.Cards);

        var response = await ClassifyAsync(lead, world.Cards);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(
            await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation),
            Is.EquivalentTo(new[] { world.RetiredFeature, world.Cards }));
    }

    [Test]
    public async Task Classification_Should_NotServeARetiredValueThoughItIsStored_When_ItsIdsAndNamesAreRead()
    {
        await AssignAsync(world.RetiredFeature, world.Cards);

        var response = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.ClassificationValueIds, Is.EqualTo(new[] { world.Cards }));
            Assert.That(response.Features, Is.EqualTo(new[] { "Cards" }));
        });
    }

    [Test]
    public async Task Classification_Should_WriteNoSecondVersion_When_TheSameValuesComeInAnotherOrder()
    {
        // The content hash digests the edit's JSON, so an unsorted list would make two equal classifications hash differently and fill
        // the version list with empty diffs — the noise plan §6j added the hash to keep out.
        var first = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking,
            Full,
            Edit("Stable").With("classificationValueIds", new[] { world.Cards.ToString("D"), world.CardsThreeDSecure.ToString("D") }),
            null,
            Cancellation);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), first.Content);
        var after = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation)).Count;

        var reversed = await Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking,
            Full,
            Edit("Stable").With("classificationValueIds", new[] { world.CardsThreeDSecure.ToString("D"), world.Cards.ToString("D") }),
            null,
            Cancellation);

        Assert.That(reversed.StatusCode, Is.EqualTo(HttpStatusCode.OK), reversed.Content);
        Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(after));
    }

    [Test]
    public async Task Classification_Should_WriteAVersion_When_OnlyTheClassificationChanges()
    {
        // The other half of the rule above, and the reason classification had to join the hash rather than merely the snapshot: before
        // this slice, a save that reclassified a case recorded no version at all.
        var first = await ClassifyAsyncAs("Stable", world.Cards);
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), first.Content);
        var after = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation)).Count;

        var changed = await ClassifyAsyncAs("Stable", world.CardsThreeDSecure);

        Assert.That(changed.StatusCode, Is.EqualTo(HttpStatusCode.OK), changed.Content);
        Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(after + 1));
    }

    [Test]
    public async Task Classification_Should_Answer403AndStoreNothing_When_AViewerClassifies()
    {
        var response = await ClassifyAsync(viewer, world.Cards);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "it is a write, gated by case:edit: " + response.Content);
        Assert.That(await CaseWrites.ClassificationOfAsync(world.Acme, Full, Cancellation), Is.Empty);
    }

    private Task<RestSharp.RestResponse> ClassifyAsyncAs(string title, params Guid[] valueIds) =>
        Api.Cases(lead).UpdateJsonRawAsync(
            world.Banking,
            Full,
            Edit(title).With("classificationValueIds", valueIds.Select(id => id.ToString("D")).ToList()),
            null,
            Cancellation);
}
