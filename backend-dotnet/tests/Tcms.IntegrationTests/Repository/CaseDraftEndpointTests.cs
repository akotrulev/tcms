using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET/PUT/DELETE /projects/{projectId}/cases/{caseId}/draft</c> — the autosave buffer: one row per person per case, and the save
/// that clears yours. Ported from <c>backend/src/test/java/com/tcms/repository/CaseDraftEndpointTest.java</c>, one .NET group of
/// tests per Java nested class (<c>Gate_</c>, <c>Writing_</c>, <c>Reading_</c>, <c>Staleness_</c>, <c>Promotion_</c>).
/// </summary>
/// <remarks>
/// What the Java class caught: a save that does not clear the buffer (invisible to every other test: it breaks the next mount); a
/// draft that outlives its case's version without saying so; absence of a draft read as absence of the case; a Viewer reading somebody's
/// unfinished sentences; a buffer that was validated (autosave refusing a blank title mid-sentence); and a shared buffer that named
/// nobody. A draft belongs to one person and one case, so the isolation the Java asserted is observed by signing two people in: the
/// engineer and the lead. Each test seeds two fresh companies, so a draft one test writes is the test's own.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseDraftEndpointTests : BothBackendsTest
{
    private CaseDraftWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseDraftSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AViewerReadsTheDraft()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(1, "Half a ti"), HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(viewer).DraftRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "case:edit, not the project:read every role holds: a draft is somebody's unfinished sentence");
    }

    [Test]
    public async Task Gate_Should_LetAViewerReadTheCase_When_TheDraftIsRefused()
    {
        var response = await Api.Cases(viewer).GetRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the refusal is the permission, not a broken route");
    }

    [Test]
    public async Task Gate_Should_Answer403AndBufferNothing_When_AViewerWritesADraft()
    {
        var response = await Api.Cases(viewer).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(1, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Checkout, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer403AndKeepTheBuffer_When_AViewerDiscardsADraft()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(1, "mine"), HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(viewer).DiscardDraftRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Checkout, Cancellation), Is.Not.Empty, "a 403 that discarded anyway is worse than either answer alone");
    }

    [Test]
    public async Task Gate_Should_NameThePermissionAndNeverThePermissionKey_When_ADraftWriteIsForbidden()
    {
        var response = await Api.Cases(viewer).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(1, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:edit"), "a key is not actionable by someone who cannot grant it to themselves");
            Assert.That(ApiClient.Body(response), Does.Contain("permission"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_AMemberWithNoGrantWritesADraft()
    {
        var response = await Api.Cases(noGrant).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(1, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "membership conveys nothing: 403 would confirm the project exists");
    }

    [Test]
    public async Task Gate_Should_Answer404AndBufferNothing_When_TheCaseIsInAnotherProjectOfTheCompany()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.Banking, world.LockedCase, DraftBodies.Titled(1, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project gate is not the case gate");
        Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.LockedCase, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseBelongsToAnotherCompany()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.UmbraBanking, world.UmbraCase, DraftBodies.Titled(1, "nope"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "not a 403");
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenReadsTheDraft()
    {
        var response = await Api.Cases(string.Empty).DraftRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Writing_Should_BufferTheDraftBlankTitleAndAll_When_ItIsHalfWritten()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.HalfWritten(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "autosave that refuses a blank title fails mid-sentence: " + response.Content);
        var draft = ApiClient.Deserialize<Harness.Dtos.CaseDraftDto>(response);
        Assert.Multiple(() =>
        {
            Assert.That(draft.Content.Objective, Is.EqualTo("Half a thou"));
            Assert.That(draft.Content.Title, Is.Empty);
        });
    }

    [Test]
    public async Task Writing_Should_KeepOneBufferPerPerson_When_TwoPeopleDraftTheSameCase()
    {
        await Api.Cases(engineer).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "Engineer's words"), HttpStatusCode.OK, Cancellation);

        var leadsView = await Api.Cases(lead).DraftRawAsync(Crew.Banking, world.Checkout, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "Lead's words"), HttpStatusCode.OK, Cancellation);
        var engineers = await Api.Cases(engineer).DraftAsync(Crew.Banking, world.Checkout, HttpStatusCode.OK, Cancellation);
        var leads = await Api.Cases(lead).DraftAsync(Crew.Banking, world.Checkout, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(leadsView.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the lead has buffered nothing on this case, so there is nothing to restore");
            Assert.That(engineers.Content.Title, Is.EqualTo("Engineer's words"), "the lead's write did not overwrite the engineer's");
            Assert.That(leads.Content.Title, Is.EqualTo("Lead's words"));
            Assert.That(await CaseWrites.DraftRowCountAsync(Crew.Acme, Cancellation), Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Writing_Should_ServeNoUpdatedByButStillServeUpdatedAt_When_ADraftIsRead()
    {
        await Api.Cases(engineer).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "Engineer's words"), HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(engineer).DraftRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Not.Contain("updatedBy"), "under the (case, user) key it could only ever answer 'you'");
            Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Contain("updatedAt"), "when it was buffered is still served");
        });
    }

    [Test]
    public async Task Writing_Should_ReplaceTheFirstAutosaveWholesale_When_ASecondOneArrives()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.WithObjective("First", "Present at first"), HttpStatusCode.OK, Cancellation);

        var second = await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "Second"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(second.Content.Title, Is.EqualTo("Second"));
            Assert.That(second.Content.Objective, Is.Null, "a merge would have to decide what an absent field means");
        });
    }

    [Test]
    public async Task Writing_Should_LeaveOneRowAndNoVersion_When_ThreeAutosavesArrive()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "one"), HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "two"), HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "three"), HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.DraftRowCountAsync(Crew.Acme, Cancellation), Is.EqualTo(1), "a buffer that accumulated rows would be a second history made of keystrokes");
            Assert.That(await CaseWrites.VersionRowCountAsync(Crew.Acme, Cancellation), Is.Zero, "buffering wrote no case version at all");
        });
    }

    [Test]
    public async Task Writing_Should_Answer400NamingTheLockVersion_When_ItIsAbsent()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.WithoutLockVersion(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(response), Does.Contain("lockVersion"), "every value it could default to is a claim about which version the draft was written against");
            Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Checkout, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Writing_Should_Answer400BeforeTheCaseIsLookedUp_When_TheBodyIsMalformed()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.Banking, world.LockedCase, DraftBodies.WithoutLockVersion(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a malformed request is malformed whichever case it names: " + response.Content);
    }

    [Test]
    public async Task Writing_Should_Answer400OnTheContent_When_TheDraftIsOverTheCeiling()
    {
        var response = await Api.Cases(lead).BufferDraftRawAsync(Crew.Banking, world.Checkout, DraftBodies.OverTheCeiling(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a field error, not a 500");
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(response), Does.Contain("content"));
            Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Checkout, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Reading_Should_Answer204WithNoBody_When_NothingIsBuffered()
    {
        var response = await Api.Cases(lead).DraftRawAsync(Crew.Banking, world.Refund, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "an ordinary state of a perfectly readable case, not a missing resource");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Reading_Should_Answer404_When_TheCaseIsUnreachable()
    {
        var response = await Api.Cases(lead).DraftRawAsync(Crew.Banking, world.LockedCase, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "204 means readable and nothing buffered; 404 means not yours");
    }

    [Test]
    public async Task Reading_Should_ServeWhatWasBufferedInTheSameOrder_When_ADraftHasSteps()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.WithSteps(), HttpStatusCode.OK, Cancellation);

        var draft = await Api.Cases(lead).DraftAsync(Crew.Banking, world.Checkout, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(draft.Content.Title, Is.EqualTo("Checkout, revised"));
            Assert.That(draft.Content.Steps.Select(step => step.Action), Is.EqualTo(new[] { "Open the basket", "Pay with the saved card" }), "the step order is what makes a restored draft the same draft");
        });
    }

    [Test]
    public async Task Reading_Should_ServeTheServersOwnUpdatedAt_When_ADraftIsBuffered()
    {
        var draft = await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "typed"), HttpStatusCode.OK, Cancellation);

        Assert.That(draft.UpdatedAt, Is.Not.EqualTo(default(DateTimeOffset)), "two clocks disagreeing about when work was last safe is a small lie told where trust is the feature");
    }

    [Test]
    public async Task Staleness_Should_NotBeStale_When_TheDraftWasWrittenAgainstTheCurrentVersion()
    {
        var current = await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Checkout, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(current, "up to date"), HttpStatusCode.OK, Cancellation);

        var draft = await Api.Cases(lead).DraftAsync(Crew.Banking, world.Checkout, HttpStatusCode.OK, Cancellation);

        Assert.That(draft.Stale, Is.False);
    }

    [Test]
    public async Task Staleness_Should_SayStaleAndStillServeTheWords_When_TheCaseMovedOnAfterTheDraftWasWritten()
    {
        var before = await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Checkout, Cancellation);
        await Api.Cases(engineer).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(before, "the engineer's words"), HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Checkout, DraftBodies.CaseEdit("The lead's edit", Crew.Payments), before.ToString(), HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Checkout, Cancellation), Is.GreaterThan(before), "the save must actually have moved the case, or this asserts nothing");
        await Api.Cases(engineer).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(before, "the engineer's words"), HttpStatusCode.OK, Cancellation);

        var draft = await Api.Cases(engineer).DraftAsync(Crew.Banking, world.Checkout, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(draft.Stale, Is.True);
            Assert.That(draft.Content.Title, Is.EqualTo("the engineer's words"), "advisory, never enforcing: the words are the author's");
        });
    }

    [Test]
    public async Task Promotion_Should_ClearTheBuffer_When_TheCaseIsSaved()
    {
        var version = await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Settlement, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Settlement, DraftBodies.Titled(version, "unsaved words"), HttpStatusCode.OK, Cancellation);
        Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Settlement, Cancellation), Is.Not.Empty);

        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Settlement, DraftBodies.CaseEdit("Settlement, saved properly", Crew.Payments), version.ToString(), HttpStatusCode.OK, Cancellation);
        var next = await Api.Cases(lead).DraftRawAsync(Crew.Banking, world.Settlement, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Settlement, Cancellation), Is.Empty);
            Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the editor's next mount is offered nothing to restore");
        });
    }

    [Test]
    public async Task Promotion_Should_LeaveAColleaguesBufferAndMarkItStale_When_SomebodyElseSaves()
    {
        var version = await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Settlement, Cancellation);
        await Api.Cases(engineer).BufferDraftAsync(Crew.Banking, world.Settlement, DraftBodies.Titled(version, "engineer's words"), HttpStatusCode.OK, Cancellation);

        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Settlement, DraftBodies.CaseEdit("Lead saved", Crew.Payments), version.ToString(), HttpStatusCode.OK, Cancellation);
        var offered = await Api.Cases(engineer).DraftAsync(Crew.Banking, world.Settlement, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Settlement, Cancellation), Is.EqualTo(new[] { Crew.Engineer }), "the engineer's unsaved work survives a save they did not make");
            Assert.That(offered.Content.Title, Is.EqualTo("engineer's words"));
            Assert.That(offered.Stale, Is.True, "the case moved on, and that is all the colleague's save did");
        });
    }

    [Test]
    public async Task Promotion_Should_KeepTheBuffer_When_TheSaveIsRefusedForABlankTitle()
    {
        var version = await CaseWrites.LockVersionOfAsync(Crew.Acme, world.Settlement, Cancellation);
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Settlement, DraftBodies.Titled(version, "still needed"), HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.Settlement, DraftBodies.CaseEdit(string.Empty, Crew.Payments), version.ToString(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a blank title is refused by the save: " + response.Content);
        Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Settlement, Cancellation), Is.Not.Empty, "the clear runs after validation, so the work the author was about to lose is still buffered");
    }

    [Test]
    public async Task Promotion_Should_DropTheBufferAndLeaveTheCase_When_TheDraftIsDiscarded()
    {
        await Api.Cases(lead).BufferDraftAsync(Crew.Banking, world.Checkout, DraftBodies.Titled(0, "throw this away"), HttpStatusCode.OK, Cancellation);

        var response = await Api.Cases(lead).DiscardDraftRawAsync(Crew.Banking, world.Checkout, Cancellation);
        var read = await Api.Cases(lead).GetRawAsync(Crew.Banking, world.Checkout, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.DraftUsersAsync(Crew.Acme, world.Checkout, Cancellation), Is.Empty);
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "discarding a draft is not deleting a case");
        });
    }

    [Test]
    public async Task Promotion_Should_Answer204Twice_When_ADraftThatIsNotThereIsDiscarded()
    {
        var first = await Api.Cases(lead).DiscardDraftRawAsync(Crew.Banking, world.Refund, Cancellation);
        var second = await Api.Cases(lead).DiscardDraftRawAsync(Crew.Banking, world.Refund, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "the caller asked for a state and that is the state it is in");
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        });
    }
}
