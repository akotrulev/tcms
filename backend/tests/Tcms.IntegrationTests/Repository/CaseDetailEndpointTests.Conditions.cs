using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class CaseDetailEndpointTests
{
    [Test]
    public async Task Conditions_Should_ResolveTheWholePreconditionListInOrderWithItsMarkers_When_TheCaseIsRead()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                body.Preconditions.Select(entry => entry.Title),
                Is.EqualTo(new[]
                {
                    "Accept the cookie banner",
                    "Log in as standard user",
                    "Seed a settled payment",
                    "Reset the test payment data",
                    "Check the merchant is verified",
                }),
                "position order (the banner is written second and sits at 0); the opted-out, inline and retired entries absent; 'Log in' a second time and 'Seed a settled payment' on the case deduped against the inherited copy that wins by being first");
            Assert.That(
                body.Preconditions.Select(entry => entry.InheritedFrom),
                Is.EqualTo(new string?[] { "Partial refunds", "Partial refunds", "Partial refunds", "Partial refunds", null }),
                "one suite now names them all; the case's own names none");
            Assert.That(body.Preconditions.Select(entry => entry.Inherited), Is.EqualTo(new[] { true, true, true, true, false }));
        });
    }

    [Test]
    public async Task Conditions_Should_MarkTheCasesOwnConditionLocalAndNameNoSuite_When_ItIsServed()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        var own = body.Preconditions.Single(entry => entry.Title == "Check the merchant is verified");
        Assert.Multiple(() =>
        {
            Assert.That(own.Inherited, Is.False);
            Assert.That(own.InheritedFrom, Is.Null, "inherited and inheritedFrom are set together and neither is meaningful alone");
        });
    }

    [Test]
    public async Task Conditions_Should_MarkAConditionOnTheCasesOwnSuiteInherited_When_TheCaseDidNotAttachIt()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        var nearest = body.Preconditions.Single(entry => entry.Title == "Reset the test payment data");
        Assert.Multiple(() =>
        {
            Assert.That(nearest.Inherited, Is.True, "editing it still reaches every sibling filed in that suite: marking it local removes the warning from the commonest case there is");
            Assert.That(nearest.InheritedFrom, Is.EqualTo("Partial refunds"));
        });
    }

    [Test]
    public async Task Conditions_Should_RemoveAnOptedOutConditionFromTheList_When_TheCaseDeclinedIt()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.Preconditions.Select(entry => entry.Title), Does.Not.Contain("Confirm the terms and conditions"), "gone, not flagged in it");
    }

    [Test]
    public async Task Conditions_Should_ServeTheDeclinedRowOnItsOwnList_When_TheCaseDeclinedIt()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.DeclinedPreconditions.Select(entry => entry.Title), Is.EqualTo(new[] { "Confirm the terms and conditions" }), "a decline that vanishes without trace is a decline nobody can undo");
            Assert.That(body.DeclinedPreconditions[0].Inherited, Is.True, "a decline is always against an inherited attachment");
            Assert.That(body.DeclinedPreconditions[0].InheritedFrom, Is.EqualTo("Partial refunds"));
        });
    }

    [Test]
    public async Task Conditions_Should_KeepTheDeclinedListOutOfTheProcedure_When_ACaseDeclinesOneKind()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(body.Preconditions.Select(entry => entry.Title), Does.Not.Contain("Confirm the terms and conditions"));
            Assert.That(body.DeclinedPostconditions, Is.Empty, "the case declines no cleanup condition: empty, never absent");
        });
    }

    [Test]
    public async Task Conditions_Should_ServeTwoEmptyDeclinedArraysNotTwoMissingKeys_When_TheCaseDeclinesNothing()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["bystander"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var body = ApiClient.Deserialize<TestCase>(response);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).Names(), Is.SupersetOf(new[] { "declinedPreconditions", "declinedPostconditions" }));
            Assert.That(body.DeclinedPreconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Conditions_Should_KeyAnOptOutOnOneAttachment_When_ThePropertyIsAttachedElsewhereToo()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["bystander"], HttpStatusCode.OK, Cancellation);

        Assert.That(
            body.Preconditions.Select(entry => entry.Title),
            Does.Contain("Confirm the terms and conditions"),
            "attached at Partial refunds (opted out by another case) and again at Checkout, where this case inherits it and keeps it: keyed on the condition, one toggle would mean 'never inherit this from anywhere'");
    }

    [Test]
    public async Task Conditions_Should_DropARetiredLibraryEntry_When_ItIsStillAttached()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.Preconditions.Select(entry => entry.Title), Does.Not.Contain("Log in as the old admin"), "serving one presents a withdrawn procedure as current");
    }

    [Test]
    public async Task Conditions_Should_LeaveOutAnInlineAttachment_When_ItHasNoTitleToServe()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(
            body.Preconditions,
            Has.Count.EqualTo(5),
            "the suite carries an inline attachment and the case another: an inline row has no title to look for, so the count is the assertion");
    }

    [Test]
    public async Task Conditions_Should_DedupeTheKindsSeparately_When_TheSameEntryIsSetupAndCleanup()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                body.Postconditions.Select(entry => entry.Title),
                Is.EqualTo(new[] { "Tidy up the merchant account", "Reset the test payment data" }),
                "inherited as a PRE and attached by the case as its own POST: two actions at two times, and one shared dedupe silently drops the second");
            Assert.That(body.Postconditions[1].Inherited, Is.False, "the case's own POST attachment, not the inherited PRE one");
        });
    }

    [Test]
    public async Task Conditions_Should_KeepAPreAttachmentOutOfThePostconditions_When_BothKindsAreServed()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.Postconditions.Select(entry => entry.Title), Does.Not.Contain("Log in as standard user").And.Not.Contain("Accept the cookie banner"));
    }

    [Test]
    public async Task Conditions_Should_ServeEveryRequiredField_When_AConditionIsRead()
    {
        var response = await Api.Cases(lead).GetRawAsync(world.Banking, world.Cases["full"], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var entry = ApiClient.Deserialize<TestCase>(response).Preconditions.Single(candidate => candidate.Title == "Log in as standard user");
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).NamesOfElementTitledIn("preconditions", "Log in as standard user"),
                Is.SupersetOf(new[] { "id", "position", "title", "body", "inline", "inherited" }),
                "CaseConditionRef's required fields per openapi.yaml");
            Assert.That(entry.ConditionId, Is.EqualTo(world.Login));
            Assert.That(entry.Inline, Is.False);
            Assert.That(entry.Body, Is.EqualTo(new[] { "Open the application", "Enter valid credentials" }));
        });
    }

    [Test]
    public async Task Conditions_Should_ServeTheAttachmentsIdNotTheConditions_When_AnEntryIsInherited()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["full"], HttpStatusCode.OK, Cancellation);

        var entry = body.Preconditions.Single(candidate => candidate.Title == "Log in as standard user");
        Assert.Multiple(() =>
        {
            Assert.That(entry.Id, Is.Not.EqualTo(world.Login), "two cases referencing one condition are two rows, and the SPA keys list items on this");
            Assert.That(entry.Id, Is.EqualTo(world.PaymentsLoginAttachment), "the suite_condition id, which is also what an opt-out is keyed on");
        });
    }

    [Test]
    public async Task Conditions_Should_InheritNothing_When_TheCasesFolderIsSoftDeleted()
    {
        var body = await Api.Cases(lead).GetAsync(world.Banking, world.Cases["orphan"], HttpStatusCode.OK, Cancellation);

        Assert.That(body.Preconditions, Is.Empty, "half a chain is not a rule anyone wrote: the folder that would have carried the inheritance is gone");
    }
}
