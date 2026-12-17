using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>declinedConditionIds</c> on <c>PATCH …/cases/{caseId}</c> — the opt-out toggle, and the row a save must not delete (Java nested class <c>Declining</c>). A decline is keyed on the
/// suite <em>attachment</em>, not on the library entry; <c>DeclineCase</c> is filed in <c>DeclineSuite</c>, which imposes <c>SuiteAttachment</c> (a reference to <c>Second</c>), and
/// every save sends both condition lists empty so a decline is the only thing that varies between two calls.
/// </summary>
public sealed partial class ConditionWriteEndpointTests
{
    private const string InheritedTitle = "Navigate to Billing";

    [Test]
    public async Task Declining_Should_RemoveTheInheritedConditionFromTheProcedure_When_ItIsDeclined()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.Preconditions.Select(condition => condition.Title), Does.Not.Contain(InheritedTitle));
    }

    [Test]
    public async Task Declining_Should_ReportTheDeclineBackKeyedOnTheAttachment_When_ItIsDeclined()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(saved.DeclinedPreconditions.Select(condition => condition.Title), Is.EqualTo(new[] { InheritedTitle }), "a decline that vanishes is one the author cannot undo");
            Assert.That(saved.DeclinedPreconditions[0].Id, Is.EqualTo(world.SuiteAttachment), "the attachment's id, the same value the decline is keyed on");
        });
    }

    [Test]
    public async Task Declining_Should_LeaveTheDeclinesAlone_When_TheFieldIsAbsent()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var untouched = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, null), null, HttpStatusCode.OK, Cancellation);

        Assert.That(untouched.DeclinedPreconditions.Select(condition => condition.Title), Is.EqualTo(new[] { InheritedTitle }), "reading absent as un-decline would have every move to another suite switch a rule back on");
    }

    [Test]
    public async Task Declining_Should_TurnTheRuleBackOn_When_TheArrayIsEmpty()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var restored = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, []), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(restored.DeclinedPreconditions, Is.Empty);
            Assert.That(restored.Preconditions.Select(condition => condition.Title), Does.Contain(InheritedTitle));
        });
    }

    [Test]
    public async Task Declining_Should_WriteAVersion_When_TheDeclineIsNewContent()
    {
        var before = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, []), null, HttpStatusCode.OK, Cancellation);

        var declined = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        Assert.That(declined.CurrentVersionNo, Is.GreaterThan(before.CurrentVersionNo), "turning off a rule changes the procedure a tester performs, so the history says so");
    }

    [Test]
    public async Task Declining_Should_WriteNoVersion_When_TheSameDeclineIsResent()
    {
        var first = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var again = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        Assert.That(again.CurrentVersionNo, Is.EqualTo(first.CurrentVersionNo), "the set is sorted, not ordered");
    }

    [Test]
    public async Task Declining_Should_CollapseARepeat_When_TheArrayNamesTheAttachmentTwice()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking,
            world.DeclineCase,
            ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment, world.SuiteAttachment]),
            null,
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(saved.DeclinedPreconditions.Select(condition => condition.Title), Is.EqualTo(new[] { InheritedTitle }));
    }

    [Test]
    public async Task Declining_Should_Answer400_When_TheIdIsTheLibraryEntryBehindTheAttachment()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.Second]), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("declinedConditionIds"), "accepting it would make one toggle mean never inherit this from anywhere");
    }

    [Test]
    public async Task Declining_Should_Answer400_When_TheAttachmentIsOnASuiteTheCaseIsNotFiledIn()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.ElsewhereAttachment]), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("declinedConditionIds"));
    }

    [Test]
    public async Task Declining_Should_Answer400_When_TheAttachmentIsBehindARetiredEntry()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.RetiredAttachment]), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("declinedConditionIds"), "it is not in the procedure either, so there is nothing to turn off");
    }

    [Test]
    public async Task Declining_Should_TakeTheDeclineWithIt_When_TheSuiteAttachmentIsDetached()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);
        var declined = await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.DeclineCase, Cancellation);

        await Seed.SuiteConditionDeletedAsync(Crew.Acme, world.SuiteAttachment, Cancellation);

        Assert.That(declined, Is.EqualTo(1), "the row exists to be cascaded away");
        Assert.That(await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.DeclineCase, Cancellation), Is.Zero);
    }

    [Test]
    public async Task Declining_Should_DeleteTheDeclinesTheNewFolderDoesNotImpose_When_TheCaseIsMoved()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var moved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.NeutralSuite, null), null, HttpStatusCode.OK, Cancellation);

        var declines = await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.DeclineCase, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(declines, Is.Zero, "the row is gone, not merely unlisted");
            Assert.That(moved.DeclinedPreconditions, Is.Empty);
            Assert.That(moved.Preconditions.Select(condition => condition.Title), Does.Contain(InheritedTitle), "the destination's own attachment of the same entry arrives in force");
        });
    }

    [Test]
    public async Task Declining_Should_NotRearmTheDecline_When_TheCaseIsMovedBackHome()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.NeutralSuite, null), null, HttpStatusCode.OK, Cancellation);

        var home = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, null), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(home.Preconditions.Select(condition => condition.Title), Does.Contain(InheritedTitle), "the folder's standing rule applies again, visibly");
            Assert.That(home.DeclinedPreconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Declining_Should_AnswerOkAndNotRetainIt_When_TheMoveRestatesTheDeclineItInvalidates()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var moved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.NeutralSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var declines = await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.DeclineCase, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(moved.DeclinedPreconditions, Is.Empty, "checked against the old folder, stored against the new");
            Assert.That(declines, Is.Zero);
        });
    }

    [Test]
    public async Task Declining_Should_HashTheDeclinesTheCaseIsLeftWith_When_TheMoveWritesAVersion()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);

        var afterMove = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.NeutralSuite, null), null, HttpStatusCode.OK, Cancellation);
        var afterAnUnchangedSave = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.NeutralSuite, null), null, HttpStatusCode.OK, Cancellation);

        Assert.That(afterAnUnchangedSave.CurrentVersionNo, Is.EqualTo(afterMove.CurrentVersionNo), "a save that changed nothing wrote no version, so the move's hash was a function of the stored row");
    }

    [Test]
    public async Task Declining_Should_KeepTheDecline_When_TheEntryIsRetiredAndTheCaseSavedWithoutMentioningIt()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, [world.SuiteAttachment]), null, HttpStatusCode.OK, Cancellation);
        await Seed.ConditionRetiredAsync(Crew.Acme, world.Second, Cancellation);

        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.DeclineCase, ConditionBodies.Declining(world.DeclineSuite, null), null, HttpStatusCode.OK, Cancellation);

        var declines = await CaseWrites.OptOutCountOfAsync(Crew.Acme, world.DeclineCase, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(saved.DeclinedPreconditions, Is.Empty, "nothing renders a withdrawn procedure, so it is not on the list");
            Assert.That(declines, Is.EqualTo(1), "and the decision survives the save that could not mention it");
        });
    }
}
