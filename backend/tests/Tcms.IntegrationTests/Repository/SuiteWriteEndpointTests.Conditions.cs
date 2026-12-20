using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

public sealed partial class SuiteWriteEndpointTests
{
    [Test]
    public async Task Conditions_Should_AttachBothListsInThePayloadsOrder_When_ASuiteIsCreated()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Guarded", [cleanup, login], [login]), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                created.Preconditions.Select(condition => condition.Title),
                Is.EqualTo(new[] { "Reset the test payment data", "Log in as standard user" }),
                "the order is the payload's, not the library's: a condition list is a procedure");
            Assert.That(created.Postconditions.Select(condition => condition.Title), Is.EqualTo(new[] { "Log in as standard user" }));
            Assert.That(created.Preconditions[1].ConditionId, Is.EqualTo(created.Postconditions[0].ConditionId), "one entry, two moments");
            Assert.That(created.Preconditions[1].Id, Is.Not.EqualTo(created.Postconditions[0].Id), "two attachments, two rows, two ids");
        });
    }

    [Test]
    public async Task Conditions_Should_AssignPositionsFromTheArray_When_ASuiteIsCreated()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Ordered", [cleanup, login], []), null, HttpStatusCode.Created, Cancellation);

        Assert.That(
            await SuiteRows.AttachmentPositionsAsync(acme, created.Id, "PRE", Cancellation),
            Is.EqualTo(new[] { 0, 1 }),
            "read from the row: nothing else refuses a duplicate position");
    }

    [Test]
    public async Task Conditions_Should_LeaveAttachmentsAloneWhenAbsentAndDetachWhenEmpty_When_ASuiteIsRenamed()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Standing", [login], [cleanup]), null, HttpStatusCode.Created, Cancellation);

        var rename = await leadSuites.UpdateRawAsync(banking, created.Id, """{"name":"Renamed"}""", null, Cancellation);
        var cleared = await leadSuites.UpdateAsync(
            banking, created.Id, SuiteInputs.Named("Cleared", [], []), null, HttpStatusCode.OK, Cancellation);

        Assert.That(rename.StatusCode, Is.EqualTo(HttpStatusCode.OK), rename.Content);
        var renamed = ApiClient.Deserialize<Tcms.Http.Contract.Suite>(rename);
        Assert.Multiple(() =>
        {
            Assert.That(renamed.Preconditions, Has.Count.EqualTo(1), "the rename dialog sends neither list");
            Assert.That(renamed.Postconditions, Has.Count.EqualTo(1));
            Assert.That(cleared.Preconditions, Is.Empty);
            Assert.That(cleared.Postconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Conditions_Should_KeepEveryAttachmentIdAndOptOut_When_TheListIsReordered()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Declinable", [login, cleanup], []), null, HttpStatusCode.Created, Cancellation);
        var attachment = await SuiteRows.PreAttachmentIdAsync(acme, created.Id, login, Cancellation);
        await Seed.CaseOptOutAsync(acme, refundCases[0], attachment, Cancellation);

        await leadSuites.UpdateAsync(
            banking, created.Id, SuiteInputs.Named("Declinable", [cleanup, login], []), null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SuiteRows.PreAttachmentIdAsync(acme, created.Id, login, Cancellation), Is.EqualTo(attachment), "moved, not replaced");
            Assert.That(await SuiteRows.AttachmentPositionsAsync(acme, created.Id, "PRE", Cancellation), Is.EqualTo(new[] { 0, 1 }));
            Assert.That(await SuiteRows.OptOutsAgainstAsync(acme, attachment, Cancellation), Is.EqualTo(1), "a case's refusal survives a reorder");
        });
    }

    [Test]
    public async Task Conditions_Should_DiscardTheOptOuts_When_TheAttachmentIsDetached()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Withdrawn", [login], []), null, HttpStatusCode.Created, Cancellation);
        var attachment = await SuiteRows.PreAttachmentIdAsync(acme, created.Id, login, Cancellation);
        await Seed.CaseOptOutAsync(acme, refundCases[0], attachment, Cancellation);

        await leadSuites.UpdateAsync(
            banking, created.Id, SuiteInputs.Named("Withdrawn", [], []), null, HttpStatusCode.OK, Cancellation);

        Assert.That(await SuiteRows.OptOutsAgainstAsync(acme, attachment, Cancellation), Is.Zero, "nothing is left to decline");
    }

    [Test]
    public async Task Conditions_Should_CollapseADuplicate_When_OneListNamesAnEntryTwice()
    {
        var created = await leadSuites.CreateAsync(
            banking, SuiteInputs.Named("Twice", [login, login], []), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Preconditions, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Conditions_Should_RefuseASiblingProjectsCondition_When_ItIsAttached()
    {
        var refused = await leadSuites.CreateRawAsync(
            banking, SuiteInputs.Named("Leaky", [siblingCondition], []), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "preconditions"),
            Is.EqualTo(new[] { RefusedCondition }),
            "one message for three causes: distinguishing them confirms a condition the caller may not use");
    }

    [Test]
    public async Task Conditions_Should_RefuseARetiredCondition_When_ItIsAttachedAsCleanup()
    {
        var refused = await leadSuites.CreateRawAsync(
            banking, SuiteInputs.Named("Withdrawn procedure", [], [retiredCondition]), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.FieldErrors(refused, "postconditions"), Is.EqualTo(new[] { RefusedCondition }));
    }

    [Test]
    public async Task Conditions_Should_RefuseAnInlineBody_When_ItIsSent()
    {
        var refused = await leadSuites.CreateRawAsync(
            banking, """{"name":"Inline","preconditions":[{"inlineBody":["Be logged in"]}]}""", null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(
            ApiClient.FieldErrors(refused, "preconditions"),
            Is.EqualTo(new[] { "Attach a condition from the library. Inline conditions are not supported yet." }),
            "accepting it would be a save that succeeds and a condition the author can never see again");
    }

    [Test]
    public async Task Conditions_Should_BurnNoKey_When_AConditionListIsRefused()
    {
        var before = await leadSuites.CreateAsync(banking, SuiteInputs.Named("Before"), null, HttpStatusCode.Created, Cancellation);
        var refused = await leadSuites.CreateRawAsync(
            banking, SuiteInputs.Named("Leaky", [siblingCondition], []), null, Cancellation);

        var after = await leadSuites.CreateAsync(banking, SuiteInputs.Named("After"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(before.Key, Is.EqualTo("TS-4"));
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(after.Key, Is.EqualTo("TS-5"), "validation runs before the allocation");
        });
    }

    [Test]
    public async Task Conditions_Should_RefuseAReader_When_ConditionsAreAttached()
    {
        var refused = await readerSuites.CreateRawAsync(banking, SuiteInputs.Named("Nope", [login], []), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the gate is suite:manage, not a new key");
    }
}
