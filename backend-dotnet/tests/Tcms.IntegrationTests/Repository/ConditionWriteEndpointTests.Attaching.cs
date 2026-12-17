using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The case editor's half of <see cref="ConditionWriteEndpointTests"/>: <c>preconditions</c> and <c>postconditions</c> on <c>PATCH …/cases/{caseId}</c>, the field that used to be a
/// 400 (Java nested class <c>Attaching</c>). Position is never sent — it is assigned from the array's order — so the payload's order is the only way an author can express a
/// procedure.
/// </summary>
public sealed partial class ConditionWriteEndpointTests
{
    [Test]
    public async Task Attaching_Should_AcceptPreconditions_When_TheEditorSendsReferences()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached], []), null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }));
    }

    [Test]
    public async Task Attaching_Should_StoreThePayloadOrder_When_TwoEntriesAreSent()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached, world.Second], []), null, HttpStatusCode.OK, Cancellation);

        var detail = await Api.Cases(lead).GetAsync(Crew.Banking, world.Case, HttpStatusCode.OK, Cancellation);

        Assert.That(detail.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user", "Navigate to Billing" }));
    }

    [Test]
    public async Task Attaching_Should_ReorderThem_When_ThePayloadIsResentReversed()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached, world.Second], []), null, HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Second, world.Attached], []), null, HttpStatusCode.OK, Cancellation);

        var detail = await Api.Cases(lead).GetAsync(Crew.Banking, world.Case, HttpStatusCode.OK, Cancellation);

        Assert.That(detail.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Navigate to Billing", "Log in as standard user" }));
    }

    [Test]
    public async Task Attaching_Should_LeaveTheAttachmentsAlone_When_TheFieldIsAbsent()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached], []), null, HttpStatusCode.OK, Cancellation);

        var untouched = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, null, null), null, HttpStatusCode.OK, Cancellation);

        Assert.That(untouched.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }), "absent is the bulk actions' shape, and must not read as detach");
    }

    [Test]
    public async Task Attaching_Should_DetachEverything_When_TheListIsEmpty()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached], []), null, HttpStatusCode.OK, Cancellation);

        var cleared = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [], []), null, HttpStatusCode.OK, Cancellation);

        Assert.That(cleared.Preconditions, Is.Empty, "an author removing the last row");
    }

    [Test]
    public async Task Attaching_Should_AllowTheSameEntryAsBothKinds_When_ItIsSetupAndCleanup()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached], [world.Attached]), null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(saved.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }));
            Assert.That(saved.Postconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }));
        });
    }

    [Test]
    public async Task Attaching_Should_CollapseARepeat_When_OneListNamesTheEntryTwice()
    {
        var saved = await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached, world.Attached], []), null, HttpStatusCode.OK, Cancellation);

        Assert.That(saved.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }));
    }

    [Test]
    public async Task Attaching_Should_Answer400OnPreconditions_When_TheEntryIsASiblingProjects()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Foreign], []), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("preconditions"), "the foreign key would have taken it; only the validator refuses");
    }

    [Test]
    public async Task Attaching_Should_Answer400OnPreconditions_When_TheEntryIsRetired()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Retired], []), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("preconditions"));
    }

    [Test]
    public async Task Attaching_Should_Answer400OnPreconditions_When_ThePreconditionCarriesAnInlineBody()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(
            Crew.Banking, world.Case, ConditionBodies.AttachingInline(world.Suite, "Do it by hand"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("preconditions"), "refused rather than stored where nothing can render it");
    }

    [Test]
    public async Task Attaching_Should_ShowTheEditedEntry_When_ItIsAttachedAndThenEdited()
    {
        await Api.Cases(lead).UpdateJsonAsync(
            Crew.Banking, world.Case, ConditionBodies.Attaching(world.Suite, [world.Attached], []), null, HttpStatusCode.OK, Cancellation);
        await Api.Conditions(lead).UpdateAsync(
            Crew.Banking,
            world.Attached,
            0,
            ConditionBodies.Of("Log in as an auditor", "PRE", ["Open the console"]),
            HttpStatusCode.OK,
            Cancellation);

        var detail = await Api.Cases(lead).GetAsync(Crew.Banking, world.Case, HttpStatusCode.OK, Cancellation);

        Assert.That(detail.Preconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as an auditor" }), "the two halves together");
    }
}
