using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST</c> and <c>PUT /projects/{projectId}/conditions</c> — the writers the library was given. Ported from
/// <c>backend/src/test/java/com/tcms/repository/ConditionWriteEndpointTest.java</c>, one .NET group of tests per Java nested class: <c>Creating_</c> and <c>Editing_</c> here,
/// <c>Attaching_</c> and <c>Declining_</c> in their own files.
/// </summary>
/// <remarks>
/// What the Java class caught: an <c>If-Match</c> that cannot fail (<c>lock_version</c> mapped without <c>@Version</c> reads 0 for ever, so a stale precondition is
/// indistinguishable from a current one: the pair <c>Editing_Should_MoveTheVersion…</c> and <c>Editing_Should_Answer409…</c> is one check, the first making the second able to
/// fail); an edit that does not propagate (read back through a <em>case</em>, not the library, since a library read proves only that the row was written); a writer resolving by id
/// alone (a sibling project's row passes the company filter and RLS); and validation relaxed on the edit. The viewer is granted on the project and holds no
/// <c>library:manage</c>, which is what makes the 403 tests non-vacuous: a member with no grant would 404 one gate earlier. Each test seeds two fresh companies, so a case it
/// edits or an entry it retires is its own. Not in the Java class: the two anonymous-401 tests (one per verb), and every refusal asserts its status before it asserts that nothing changed.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class ConditionWriteEndpointTests : BothBackendsTest
{
    private ConditionWriteWorld world = null!;
    private string lead = string.Empty;
    private string viewer = string.Empty;
    private string outsider = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheLibrary()
    {
        world = await new ConditionWriteSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        outsider = await IssuedSessionAsync(Crew.Outsider, Crew.Umbra);
    }

    [Test]
    public async Task Creating_Should_Answer201WithTheEntry_When_TheLeadCreatesOne()
    {
        var created = await Api.Conditions(lead).CreateAsync(
            Crew.Banking,
            ConditionBodies.Of("Seed a captured payment", "PRE", ["Insert the payment", "Settle it"]),
            HttpStatusCode.Created,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Title, Is.EqualTo("Seed a captured payment"));
            Assert.That(created.Type.ToString(), Is.EqualTo("PRE"));
            Assert.That(created.Body, Is.EqualTo(new[] { "Insert the payment", "Settle it" }));
        });
    }

    [Test]
    public async Task Creating_Should_StartBothCountsAtZeroAndTheVersionAtZero_When_NothingAttachesTheNewEntry()
    {
        var created = await Api.Conditions(lead).CreateAsync(
            Crew.Banking, ConditionBodies.Of("Open the console", "PRE", ["Navigate to /admin"]), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.UsageCount, Is.Zero);
            Assert.That(created.SuiteUsageCount, Is.Zero);
            Assert.That(created.LockVersion, Is.Zero);
        });
    }

    [Test]
    public async Task Creating_Should_ListTheEntryInTheProjectItWasCreatedIn_When_ItIsCreated()
    {
        var created = await Api.Conditions(lead).CreateAsync(
            Crew.Banking, ConditionBodies.Of("Restore the merchant balance", "BOTH", ["Run the restore job"]), HttpStatusCode.Created, Cancellation);

        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(library.Select(entry => entry.Title), Does.Contain("Restore the merchant balance"));
            Assert.That(library.Select(entry => entry.Id), Does.Contain(created.Id));
        });
    }

    [Test]
    public async Task Creating_Should_DropBlankBodyLinesAndKeepTheOrder_When_TheBodyEndsInBlanks()
    {
        var created = await Api.Conditions(lead).CreateAsync(
            Crew.Banking, ConditionBodies.Of("Trailing blanks", "PRE", ["First", "   ", "Second", ""]), HttpStatusCode.Created, Cancellation);

        Assert.That(created.Body, Is.EqualTo(new[] { "First", "Second" }));
    }

    [Test]
    public async Task Creating_Should_Answer400OnBodyAndStoreNothing_When_TheBodyIsOnlyBlankLines()
    {
        var response = await Api.Conditions(lead).CreateRawAsync(Crew.Banking, ConditionBodies.Of("Nothing in it", "PRE", ["  ", ""]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var stored = await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("body"));
            Assert.That(stored, Is.EqualTo(4), "the four the fixture wrote, and no empty block beside them");
        });
    }

    [Test]
    public async Task Creating_Should_Answer400OnTitleAndType_When_BothAreMissing()
    {
        var response = await Api.Conditions(lead).CreateRawAsync(Crew.Banking, ConditionBodies.BodyOnly(["Something"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EquivalentTo(new[] { "title", "type" }), "type is not defaulted to BOTH: that would offer it in both pickers");
    }

    [Test]
    public async Task Creating_Should_Answer403AndWriteNothing_When_AViewerCreates()
    {
        var response = await Api.Conditions(viewer).CreateRawAsync(Crew.Banking, ConditionBodies.Of("Anything", "PRE", ["Do it"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the viewer reaches the project, so the refusal is the permission and not an earlier gate");
        Assert.That(await CaseWrites.RowCountAsync(Crew.Acme, "condition", Cancellation), Is.EqualTo(4));
    }

    [Test]
    public async Task Creating_Should_Answer404_When_TheProjectIsUngrantedOrAnotherClients()
    {
        var ungranted = await Api.Conditions(lead).CreateRawAsync(Crew.Locked, ConditionBodies.Of("Anything", "PRE", ["Do it"]), Cancellation);
        var foreign = await Api.Conditions(outsider).CreateRawAsync(Crew.Banking, ConditionBodies.Of("Anything", "PRE", ["Do it"]), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "never 403: the gate discloses nothing");
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Creating_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Conditions(string.Empty).CreateRawAsync(Crew.Banking, ConditionBodies.Of("Anything", "PRE", ["Do it"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Editing_Should_Answer200WithTheNewContent_When_TheLeadEdits()
    {
        var updated = await Api.Conditions(lead).UpdateAsync(
            Crew.Banking,
            world.Attached,
            0,
            ConditionBodies.Of("Log in as an auditor", "PRE", ["Open the console", "Use the audit role"]),
            HttpStatusCode.OK,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(updated.Title, Is.EqualTo("Log in as an auditor"));
            Assert.That(updated.Body, Is.EqualTo(new[] { "Open the console", "Use the audit role" }));
        });
    }

    [Test]
    public async Task Editing_Should_MoveTheVersionOnEveryEdit_When_TheEntryIsEditedTwice()
    {
        var first = await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("First edit", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);
        var second = await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, 1, ConditionBodies.Of("Second edit", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.LockVersion, Is.EqualTo(1), "without a version that moves, no If-Match can ever fail");
            Assert.That(second.LockVersion, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Editing_Should_Answer409AndLeaveTheEntry_When_IfMatchIsStale()
    {
        await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Moved on", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);

        var stale = await Api.Conditions(lead).UpdateRawAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Written over the top", "PRE", ["Step"]), Cancellation);

        Assert.That(stale.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), stale.Content);
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);
        Assert.That(library.Single(entry => entry.Id == world.Attached).Title, Is.EqualTo("Moved on"), "the refusal is a refusal, not a 409 issued after the write landed");
    }

    [Test]
    public async Task Editing_Should_BeLastWriteWins_When_IfMatchIsAbsent()
    {
        await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Moved on", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);

        var updated = await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, null, ConditionBodies.Of("Overwritten knowingly", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);

        Assert.That(updated.Title, Is.EqualTo("Overwritten knowingly"), "right for an importer with no prior read, wrong for an editor, which is why the SPA always sends it");
    }

    [Test]
    public async Task Editing_Should_ReachTheAttachedCase_When_TheEntryIsEdited()
    {
        await Api.Conditions(lead).UpdateAsync(
            Crew.Banking,
            world.Attached,
            0,
            ConditionBodies.Of("Log in as an auditor", "PRE", ["Open the console"]),
            HttpStatusCode.OK,
            Cancellation);

        var detail = await Api.Cases(lead).GetAsync(Crew.Banking, world.Case, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(detail.Preconditions[0].Title, Is.EqualTo("Log in as an auditor"), "read through the case: a library read cannot tell a reference from a copy");
            Assert.That(detail.Preconditions[0].Body, Is.EqualTo(new[] { "Open the console" }));
        });
    }

    [Test]
    public async Task Editing_Should_ServeTheDerivedCounts_When_TheStoredColumnSaysOtherwise()
    {
        var updated = await Api.Conditions(lead).UpdateAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Still attached", "PRE", ["Step"]), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(updated.UsageCount, Is.EqualTo(1), "the fixture stores 99 against exactly one live attachment");
            Assert.That(updated.SuiteUsageCount, Is.Zero);
        });
    }

    [Test]
    public async Task Editing_Should_Answer400OnBody_When_TheBodyIsOnlyBlankLines()
    {
        var response = await Api.Conditions(lead).UpdateRawAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Empty now", "PRE", [" "]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("body"), "a rule enforced on create and relaxed here lets an entry reach every attached case in a state the create refused");
    }

    [Test]
    public async Task Editing_Should_Answer404_When_TheEntryIsRetired()
    {
        var response = await Api.Conditions(lead).UpdateRawAsync(
            Crew.Banking, world.Retired, 0, ConditionBodies.Of("Back from the dead", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
    }

    [Test]
    public async Task Editing_Should_Answer404_When_TheEntryBelongsToASiblingProject()
    {
        var response = await Api.Conditions(lead).UpdateRawAsync(
            Crew.Banking, world.Foreign, 0, ConditionBodies.Of("Reached across", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "same company, so the company filter and RLS admit it: only the project predicate refuses it");
    }

    [Test]
    public async Task Editing_Should_Answer404_When_TheIdIsUnknown()
    {
        var response = await Api.Conditions(lead).UpdateRawAsync(
            Crew.Banking, Ids.NewId(), 0, ConditionBodies.Of("Ghost", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "it looks exactly like the retired and the sibling's");
    }

    [Test]
    public async Task Editing_Should_Answer403AndLeaveTheEntry_When_AViewerEdits()
    {
        var response = await Api.Conditions(viewer).UpdateRawAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Anything", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var library = await Api.Conditions(lead).ListAsync(Crew.Banking, HttpStatusCode.OK, Cancellation);
        Assert.That(library.Single(entry => entry.Id == world.Attached).Title, Is.EqualTo("Log in as standard user"));
    }

    [Test]
    public async Task Editing_Should_Answer403BeforeItLooksForTheEntry_When_AViewerNamesAnIdNothingHolds()
    {
        var response = await Api.Conditions(viewer).UpdateRawAsync(
            Crew.Banking, Ids.NewId(), 0, ConditionBodies.Of("Ghost", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "or the refusal is an existence oracle for a library the viewer may not manage");
    }

    [Test]
    public async Task Editing_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Conditions(string.Empty).UpdateRawAsync(
            Crew.Banking, world.Attached, 0, ConditionBodies.Of("Anything", "PRE", ["Step"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
