using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>PATCH /projects/{projectId}/cases/{caseId}</c> — the first write in the product. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseUpdateEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Versioning_</c>, <c>Steps_</c>, <c>Concurrency_</c>, <c>Validation_</c>, <c>Partial_</c>, <c>Refused_</c>, <c>Tags_</c>, <c>Unfiled_</c>,
/// <c>Classification_</c>, <c>Audit_</c>), a partial class: the gate, versioning, steps and concurrency here, <c>Validation_</c> in
/// <c>.Validation</c>, <c>Partial_</c> with <c>Refused_</c>, <c>Tags_</c> and <c>Unfiled_</c> in <c>.Partial</c>, <c>Classification_</c> in
/// <c>.Classification</c> and <c>Audit_</c> in <c>.Audit</c>.
/// </summary>
/// <remarks>
/// <para>
/// The failures the Java class exists to catch, and most of them are silent: a write gated like a read (a Viewer reads, so a Viewer
/// would write); steps replaced instead of updated (<c>step_result</c> references <c>test_step.id</c>, so a delete-and-reinsert orphans
/// every recorded result, and the steps come out correct either way — the ids are what is asserted); a version written on every save,
/// or on none; a stale editor overwriting a newer change (the entity is loaded fresh inside the transaction, so only the
/// <c>If-Match</c> check can see it); a field accepted and discarded; and, since B1, a body that does not mention a field being read as
/// "clear it".
/// </para>
/// <para>
/// <c>If-Match</c> carries the <c>lockVersion</c> the client read. Missing is last-write-wins; stale is <c>409</c> with the Java's
/// <c>Problem</c> ("Someone else saved first") and no <c>errors</c>; malformed, quoted-or-not, is <c>400</c> keyed on <c>If-Match</c>; a weak
/// ETag is the same <c>400</c>. Each test seeds two fresh companies, where the Java reset the case tables between tests.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class CaseUpdateEndpointTests : BothBackendsTest
{
    private CaseUpdateWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    private Guid Full => world.Cases["full"];

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseUpdateSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Gate_Should_UpdateTheCase_When_ATestLeadHoldingCaseEditEditsIt()
    {
        var updated = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(updated.Title, Is.EqualTo("Renamed"));
    }

    [Test]
    public async Task Gate_Should_AllowACaseTheEngineerDidNotAuthor_When_CaseEditIsNotOwnQualified()
    {
        // Roles spec §A5 listed case:edit among the OWN-qualified permissions, contradicting the permission table: a Test Engineer is
        // never blocked from producing, only from unmaking someone else's work. The case is owned by the lead.
        var updated = await Api.Cases(engineer).UpdateJsonAsync(
            world.Banking, Full, Edit("Engineer's fix"), null, HttpStatusCode.OK, Cancellation);

        Assert.That(updated.Title, Is.EqualTo("Engineer's fix"));
    }

    [Test]
    public async Task Gate_Should_Answer403AndLeaveTheCase_When_AViewerWhoCanReadItEditsIt()
    {
        var read = await Api.Cases(viewer).GetRawAsync(world.Banking, Full, Cancellation);
        Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a Viewer must not be able to read the case first and then rewrite it");

        var response = await Api.Cases(viewer).UpdateJsonRawAsync(world.Banking, Full, Edit("Viewer wrote this"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Full refund to card"));
    }

    [Test]
    public async Task Gate_Should_NameTheActionAndNeverThePermissionKey_When_AnEditIsForbidden()
    {
        var response = await Api.Cases(viewer).UpdateJsonRawAsync(world.Banking, Full, Edit("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(403));
            Assert.That(problem.Detail, Does.Contain("permission to edit test cases"));
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:edit"), "naming it publishes the catalogue to the one caller who cannot use it");
        });
    }

    [Test]
    public async Task Gate_Should_Answer404NotForbidden_When_AMemberWithNoGrantEdits()
    {
        // 403 would confirm the project and case exist, the channel §6t closes; it is reachable only after the READ gate has passed.
        var response = await Api.Cases(noGrant).UpdateJsonRawAsync(world.Banking, Full, Edit("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseIsInASiblingProjectTheCallerWasNotGranted()
    {
        // The second gate, and the one only a two-segment path needs: without it this edits a case in a project the caller holds
        // nothing on, and every cross-company test still passes because the row genuinely is in the caller's company.
        var mobile = world.Cases["mobile"];

        var throughOwnPath = await Api.Cases(lead).UpdateJsonRawAsync(world.Mobile, mobile, Edit("x"), null, Cancellation);
        var throughGrantedPath = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, mobile, Edit("x"), null, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(throughOwnPath.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(throughGrantedPath.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, mobile, Cancellation), Is.EqualTo("Mobile login"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404AndLeakNothing_When_TheCaseIsAnotherClients()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.UmbraBanking, world.Cases["umbra"], Edit("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("RIVAL CO CONFIDENTIAL"));
            Assert.That(await CaseWrites.TitleOfAsync(world.Umbra, world.Cases["umbra"], Cancellation), Is.EqualTo("RIVAL CO CONFIDENTIAL refund"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseIsSoftDeleted()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, world.Cases["deleted"], Edit("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCaseDoesNotExist()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Ids.NewId(), Edit("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).UpdateJsonRawAsync(world.Banking, Full, Edit("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Versioning_Should_WriteAVersionAndAdvanceTheNumber_When_TheFirstEditIsSaved()
    {
        Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Is.Empty);

        var after = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed once"), null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(1));
            Assert.That(after.CurrentVersionNo, Is.EqualTo(8));
        });
    }

    [Test]
    public async Task Versioning_Should_NumberTheFirstVersionAfterTheStoredCounter_When_TheCasePredatesVersioning()
    {
        // Every case predates the write path: numbering this edit 7 would claim the edited text was what v7 said, in the one table
        // whose purpose is that past claims stay true. The gap is honest.
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed once"), null, HttpStatusCode.OK, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 8 }));
    }

    [Test]
    public async Task Versioning_Should_WriteNoVersionAndKeepTheNumber_When_IdenticalContentIsSavedAgain()
    {
        // Without this, opening a case and pressing Save produces an entry, and the version list becomes a log of who looked at it.
        var payload = Edit("Stable title");

        var first = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);
        var second = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(1));
            Assert.That(second.CurrentVersionNo, Is.EqualTo(first.CurrentVersionNo));
        });
    }

    [Test]
    public async Task Versioning_Should_AdvanceTheLockVersionOnEverySave_When_NoContentVersionWasWritten()
    {
        // The two counters are different numbers: one counts authored versions and is what a run pins, the other counts writes and
        // exists to make a concurrent edit a 409.
        var payload = Edit("Stable title");

        var first = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);
        var second = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(second.LockVersion, Is.GreaterThan(first.LockVersion));
            Assert.That(second.CurrentVersionNo, Is.EqualTo(first.CurrentVersionNo));
        });
    }

    [Test]
    public async Task Versioning_Should_WriteTheNextVersion_When_ARealChangeFollowsANoOpSave()
    {
        foreach (var title in new[] { "One", "One", "Two" })
        {
            await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit(title), null, HttpStatusCode.OK, Cancellation);
        }

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 9, 8 }));
    }

    [Test]
    public async Task Versioning_Should_CountANewChangeCommentAsAChange_When_NothingElseDiffers()
    {
        // The comment is the sentence the version list displays: one that silently failed to save because nothing else changed would be
        // a note the author believes they left.
        await Api.Cases(lead).UpdateJsonAsync(
            world.Banking, Full, Edit("Same title").With("changeComment", "Initial tidy-up"), null, HttpStatusCode.OK, Cancellation);
        await Api.Cases(lead).UpdateJsonAsync(
            world.Banking,
            Full,
            Edit("Same title").With("changeComment", "Actually, corrected the expected balance"),
            null,
            HttpStatusCode.OK,
            Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation);

        Assert.That(
            versions.Select(version => version.ChangeComment),
            Is.EqualTo(new[] { "Actually, corrected the expected balance", "Initial tidy-up" }));
    }

    [Test]
    public async Task Versioning_Should_RecordTheAuthorAndComment_When_AVersionIsWritten()
    {
        await Api.Cases(engineer).UpdateJsonAsync(
            world.Banking, Full, Edit("Renamed").With("changeComment", "Clarified the expected outcome"), null, HttpStatusCode.OK, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation);

        Assert.That(versions, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(versions[0].CreatedBy, Is.EqualTo(world.Engineer));
            Assert.That(versions[0].ChangeComment, Is.EqualTo("Clarified the expected outcome"));
            Assert.That(versions[0].Pinned, Is.False, "nothing pins yet: test_execution has no writer, so false is honest, not a placeholder");
        });
    }

    [Test]
    public async Task Versioning_Should_SnapshotTheResolvedCase_When_AVersionIsWritten()
    {
        // V1: a FULL snapshot including resolved steps. Reconstruction is O(1) and corruption stays local; a delta chain means one
        // malformed link silently changes what every later version claims to have said.
        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Snapshot me"), null, HttpStatusCode.OK, Cancellation);

        var snapshot = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation))[0].Snapshot;

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Title, Is.EqualTo("Snapshot me"));
            Assert.That(snapshot.Key, Is.EqualTo("TC-1"));
            Assert.That(snapshot.StepCount, Is.GreaterThan(0));
            Assert.That(snapshot.Has("preconditions"), Is.True);
            Assert.That(snapshot.Has("postconditions"), Is.True);
        });
    }

    [Test]
    public async Task Versioning_Should_AgreeWithTheResponse_When_TheSnapshotNamesItsVersionNumber()
    {
        // The response and the snapshot are ONE render: two would differ by exactly the field a reader checks most closely.
        var after = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, Edit("Renamed"), null, HttpStatusCode.OK, Cancellation);

        var row = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation))[0];

        Assert.Multiple(() =>
        {
            Assert.That(row.Snapshot.CurrentVersionNo, Is.EqualTo(row.VersionNo));
            Assert.That(after.CurrentVersionNo, Is.EqualTo(row.VersionNo));
        });
    }

    [Test]
    public async Task Steps_Should_KeepTheirIds_When_AStepIsSubmittedWithItsId()
    {
        // The property every recorded step result depends on. A delete-and-reinsert produces correct-looking steps with new ids,
        // orphaning every past result — invisible from the steps themselves, which is why the ids are asserted rather than the actions.
        var ids = world.Steps;
        var payload = Edit("Renamed").With(
            "steps",
            new[]
            {
                CaseBody.Step(ids.One, "Open the refund screen"),
                CaseBody.Step(ids.Two, "Enter the full amount"),
                CaseBody.Step(ids.Three, "Submit"),
            });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation);
        Assert.That(steps.Select(step => step.Id), Is.EqualTo(new[] { ids.One, ids.Two, ids.Three }));
    }

    [Test]
    public async Task Steps_Should_RewritePositionsAndChangeNoId_When_TheyAreReordered()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed").With(
            "steps",
            new[]
            {
                CaseBody.Step(ids.Three, "Submit"),
                CaseBody.Step(ids.One, "Open the refund screen"),
                CaseBody.Step(ids.Two, "Enter the full amount"),
            });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation);
        Assert.That(steps.Select(step => (step.Id, step.Position)), Is.EqualTo(new[] { (ids.Three, 0), (ids.One, 1), (ids.Two, 2) }));
    }

    [Test]
    public async Task Steps_Should_InsertAndIdentifyAStep_When_ItCarriesNoId()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed").With(
            "steps",
            new[]
            {
                CaseBody.Step(ids.One, "Open the refund screen"),
                CaseBody.Step(ids.Two, "Enter the full amount"),
                CaseBody.Step(ids.Three, "Submit"),
                CaseBody.Step(null, "Check the merchant balance"),
            });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation);
        Assert.That(steps, Has.Count.EqualTo(4));
        Assert.Multiple(() =>
        {
            Assert.That(steps[^1].Action, Is.EqualTo("Check the merchant balance"));
            Assert.That(steps[^1].Id, Is.Not.AnyOf(ids.One, ids.Two, ids.Three));
        });
    }

    [Test]
    public async Task Steps_Should_DeleteAStep_When_ItIsLeftOutOfThePayload()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed").With(
            "steps",
            new[] { CaseBody.Step(ids.One, "Open the refund screen"), CaseBody.Step(ids.Three, "Submit") });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation);
        Assert.That(steps.Select(step => step.Id), Is.EqualTo(new[] { ids.One, ids.Three }));
    }

    [Test]
    public async Task Steps_Should_UpdateInPlace_When_AStepsContentChanges()
    {
        var ids = world.Steps;
        var payload = Edit("Renamed").With(
            "steps",
            new[]
            {
                CaseBody.Step(ids.One, "Open the NEW refund screen").With("expectedResult", "The refundable balance is shown"),
                CaseBody.Step(ids.Two, "Enter the full amount"),
                CaseBody.Step(ids.Three, "Submit"),
            });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var first = (await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation))[0];
        Assert.Multiple(() =>
        {
            Assert.That(first.Id, Is.EqualTo(ids.One));
            Assert.That(first.Action, Is.EqualTo("Open the NEW refund screen"));
            Assert.That(first.ExpectedResult, Is.EqualTo("The refundable balance is shown"));
        });
    }

    [Test]
    public async Task Steps_Should_BeRefusedNotAdopted_When_TheStepIdBelongsToAnotherCase()
    {
        // Honouring it would move that step's identity, and therefore its recorded results, onto this case.
        var payload = Edit("Renamed").With("steps", new[] { CaseBody.Step(world.StepOfAnotherCase, "Steal this step") });

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, payload, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("steps"));
            Assert.That(await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation), Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task Steps_Should_KeepTheStepsAndTheirIds_When_TheCaseSwitchesToGherkin()
    {
        // ~~Plan §6a: the two formats are alternatives, so switching CLEARED the steps.~~ → §255: step_format is a LENS over one storage.
        // The old behaviour discarded, on a 200, the rows the author had just written and took their ids with them, so every step_result
        // recorded against the case was orphaned by a format toggle.
        var ids = world.Steps;
        var payload = Edit("Now in Gherkin")
            .With("stepFormat", "GHERKIN")
            .With(
                "steps",
                new[]
                {
                    CaseBody.GherkinStep(ids.One, "GIVEN", "a captured payment"),
                    CaseBody.GherkinStep(ids.Two, "WHEN", "I refund the full amount"),
                    CaseBody.GherkinStep(ids.Three, "THEN", "the payment reaches REFUNDED"),
                });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var steps = await CaseWrites.StepsOfAsync(world.Acme, Full, Cancellation);
        Assert.That(
            steps.Select(step => step.Id),
            Is.EqualTo(new[] { ids.One, ids.Two, ids.Three }),
            "the ids are what step_result anchors to, so a lens toggle must not reassign them");
    }

    [Test]
    public async Task Steps_Should_CarryKeywordDocStringAndDataTableInTheSnapshot_When_AGherkinCaseIsSaved()
    {
        // The snapshot is what an EXECUTION reads, not test_step — so a field that reaches the editor and stops at the version row is a
        // field a tester running the case never sees. That failure is invisible from the case screen, which is why the assertion is on
        // the stored JSON.
        var ids = world.Steps;
        var given = CaseBody.GherkinStep(ids.One, "GIVEN", "a captured payment").With("docString", "the whole captured amount");
        var when = CaseBody.GherkinStep(ids.Two, "WHEN", "I refund these")
            .With("dataTable", new[] { new[] { "id", "amount" }, new[] { "p-1", "100" } });
        var payload = Edit("Now in Gherkin")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { given, when, CaseBody.GherkinStep(ids.Three, "THEN", "the payment reaches REFUNDED") });

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        var snapshot = (await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation))[0].Snapshot;
        Assert.Multiple(() =>
        {
            Assert.That(snapshot.StepKeyword(0), Is.EqualTo("GIVEN"));
            Assert.That(snapshot.StepDocString(0), Is.EqualTo("the whole captured amount"));
            Assert.That(snapshot.StepDataTableCell(1, 1, 0), Is.EqualTo("p-1"));
            Assert.That(snapshot.StepDocString(2), Is.Null);
        });
    }

    [Test]
    public async Task Steps_Should_RoundTripADocStringAndATable_When_OnePerStepIsSaved()
    {
        var ids = world.Steps;
        var withDoc = CaseBody.GherkinStep(ids.One, "GIVEN", "a request body").With("docString", "{\n  \"amount\": 100\n}");
        var withTable = CaseBody.GherkinStep(ids.Two, "WHEN", "I refund these")
            .With("dataTable", new[] { new[] { "id", "amount" }, new[] { "p-1", "100" } });
        var payload = Edit("Now in Gherkin")
            .With("stepFormat", "GHERKIN")
            .With("steps", new[] { withDoc, withTable, CaseBody.GherkinStep(ids.Three, "THEN", "the payment reaches REFUNDED") });

        var after = await Api.Cases(lead).UpdateJsonAsync(world.Banking, Full, payload, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(after.Steps[0].DocString, Does.Contain("\"amount\": 100"));
            Assert.That(after.Steps[0].DataTable, Is.Null);
            Assert.That(after.Steps[1].DataTable![1][0], Is.EqualTo("p-1"));
            Assert.That(after.Steps[2].DocString, Is.Null);
        });
    }

    [Test]
    public async Task Steps_Should_BeRefusedBeforeTheCheckConstraint_When_TheKeywordIsNotRecognized()
    {
        var bad = CaseBody.Step(world.Steps.One, "Open the refund screen").With("keyword", "PERHAPS");

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("Renamed").With("steps", new[] { bad }), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("steps"));
    }

    [Test]
    public async Task Concurrency_Should_AcceptAndAdvanceTheLockVersion_When_IfMatchIsTheStoredVersion()
    {
        var stored = await CaseWrites.LockVersionOfAsync(world.Acme, Full, Cancellation);

        var updated = await Api.Cases(lead).UpdateJsonAsync(
            world.Banking, Full, Edit("Renamed"), stored.ToString(), HttpStatusCode.OK, Cancellation);

        Assert.That(updated.LockVersion, Is.GreaterThan(stored));
    }

    [Test]
    public async Task Concurrency_Should_Answer409AndChangeNothing_When_IfMatchIsStale()
    {
        // @Version alone cannot catch this: the entity is loaded fresh inside the transaction, so its version always matches itself.
        // This is the check that sees the stale editor.
        var stored = await CaseWrites.LockVersionOfAsync(world.Acme, Full, Cancellation);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("Overwritten"), (stored - 1).ToString(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("Full refund to card"));
            Assert.That(await CaseWrites.VersionsOfAsync(world.Acme, Full, Cancellation), Is.Empty);
        });
    }

    [Test]
    public async Task Concurrency_Should_TellTheCallerToReloadAndCarryNoFieldErrors_When_TheAnswerIs409()
    {
        var stored = await CaseWrites.LockVersionOfAsync(world.Acme, Full, Cancellation);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("x"), (stored - 1).ToString(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Title, Is.EqualTo("Someone else saved first"));
            Assert.That(problem.Detail, Is.EqualTo("Reload the case to see the newer version, then reapply your change."));
            Assert.That(new ServedJson(response.Content!).Names(), Does.Not.Contain("errors"), "a 409 is not about fields, and an empty errors object reads as 'no fields were wrong'");
        });
    }

    [Test]
    public async Task Concurrency_Should_RefuseTheSecondSave_When_TwoEditorsSendTheSameIfMatch()
    {
        // The lost-update scenario as a user meets it: two editors both loaded version N.
        var both = (await CaseWrites.LockVersionOfAsync(world.Acme, Full, Cancellation)).ToString();

        var first = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("First"), both, Cancellation);
        var second = await Api.Cases(engineer).UpdateJsonRawAsync(world.Banking, Full, Edit("Second"), both, Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK), first.Content);
        Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), second.Content);
        Assert.That(await CaseWrites.TitleOfAsync(world.Acme, Full, Cancellation), Is.EqualTo("First"));
    }

    [Test]
    public async Task Concurrency_Should_BeLastWriteWins_When_NoIfMatchIsSent()
    {
        // Correct for a caller with no prior read — an importer. The SPA always sends one.
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("Imported"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Concurrency_Should_AcceptAQuotedIfMatch_When_ItIsWhatHttpSaysAnEtagLooksLike()
    {
        var stored = await CaseWrites.LockVersionOfAsync(world.Acme, Full, Cancellation);

        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("Renamed"), $"\"{stored}\"", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Concurrency_Should_Answer400OnIfMatchNot409_When_TheHeaderIsNotANumber()
    {
        // 409 would send a client with a broken header into a reload-and-retry loop that cannot succeed, and the reload would look
        // like it had worked.
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("x"), "not-a-number", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Title, Is.EqualTo("Validation failed"));
            Assert.That(problem.Detail, Is.EqualTo("Check the highlighted fields."));
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "If-Match" }));
            Assert.That(
                ApiClient.FieldErrors(response, "If-Match"),
                Is.EqualTo(new[] { "Send the case's lockVersion as the If-Match header, or omit the header." }));
        });
    }

    [Test]
    public async Task Concurrency_Should_RefuseAWeakEtag_When_WeakComparisonIsTheWrongSemanticsForALostUpdate()
    {
        var response = await Api.Cases(lead).UpdateJsonRawAsync(world.Banking, Full, Edit("x"), "W/\"3\"", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "If-Match" }));
    }

    private CaseBody Edit(string title) => CaseBody.Edit(title, world.Refunds, world.Steps);
}
