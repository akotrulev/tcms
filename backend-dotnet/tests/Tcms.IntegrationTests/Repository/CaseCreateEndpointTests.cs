using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>POST /projects/{projectId}/cases</c> — the other half of authoring. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseCreateEndpointTest.java</c>, one .NET group of tests per Java nested class
/// (<c>Gate_</c>, <c>Keys_</c>, <c>VersionOne_</c>, <c>Idempotency_</c>, <c>Assigned_</c>, <c>Validation_</c>, <c>Deferred_</c>), a partial class: the
/// gate, keys and version one here, <c>Idempotency_</c> in <c>.Idempotency</c>, <c>Assigned_</c> in <c>.Assigned</c>, and <c>Validation_</c> with
/// <c>Deferred_</c> in <c>.Validation</c>.
/// </summary>
/// <remarks>
/// <para>
/// The failures the Java class exists to catch: a create gated like a read (every role holds <c>project:read</c>, so a Viewer would
/// create); a key allocated by anything other than the counter (<c>MAX(key_seq)+1</c> passes a single writer and issues duplicates
/// under an import); a created case with no version 1 (numbered 2, reproducing on a new case the gap that is honest only for cases
/// that predate versioning); a retry creating a second case; a field accepted and discarded; and a step id adopted from another case,
/// which would move that step's recorded results onto this one.
/// </para>
/// <para>
/// Each test seeds two fresh companies, so <c>TC-1</c> is the literal key of the first case a test creates: a fresh company's counter
/// starts at 1 and nothing the fixture writes moves it (its two seeded cases are keyed 900 and 901). Where the Java reset the counters
/// and the tables between tests, a fresh company is the reset. Not in the Java class: the refused creates the key tests send assert
/// their <c>400</c> first, so a refusal that never happened cannot read as a counter that did not move.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class CaseCreateEndpointTests : BothBackendsTest
{
    private CaseCreateWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheProjects()
    {
        world = await new CaseCreateSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(world.Lead, world.Acme);
        engineer = await IssuedSessionAsync(world.Engineer, world.Acme);
        viewer = await IssuedSessionAsync(world.Viewer, world.Acme);
        noGrant = await IssuedSessionAsync(world.NoGrant, world.Acme);
        outsider = await IssuedSessionAsync(world.Outsider, world.Umbra);
    }

    [Test]
    public async Task Gate_Should_Answer201WithTheWholeCase_When_ATestLeadCreates()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("First case"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Title, Is.EqualTo("First case"));
    }

    [Test]
    public async Task Gate_Should_Answer201_When_ATestEngineerCreates()
    {
        var response = await Api.Cases(engineer).CreateJsonRawAsync(world.Banking, Payload("Engineer's case"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "case:create is theirs unqualified: " + response.Content);
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerWhoCanReadTheProjectCreates()
    {
        var list = await Api.Cases(viewer).ListRawAsync(world.Banking, CaseQuery.Empty, Cancellation);
        Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a Viewer must be able to read the list and still not add to it");

        var response = await Api.Cases(viewer).CreateJsonRawAsync(world.Banking, Payload("Viewer wrote this"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_NameTheActionAndNeverThePermissionKey_When_ACreateIsForbidden()
    {
        var response = await Api.Cases(viewer).CreateJsonRawAsync(world.Banking, Payload("nope"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("permission to create test cases"));
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:create"), "naming it publishes the catalogue to the one caller who cannot use it");
        });
    }

    [Test]
    public async Task Gate_Should_Answer404WithNoBody_When_AMemberWithNoGrantCreates()
    {
        var response = await Api.Cases(noGrant).CreateJsonRawAsync(world.Banking, Payload("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "403 would confirm the project exists, the channel §6t closes");
        Assert.That(ApiClient.Body(response), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheProjectIsInTheCallersCompanyAndUngranted()
    {
        var response = await Api.Cases(engineer).CreateJsonRawAsync(
            world.Locked, CaseBody.NewCase("x", world.LockedSuite), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Locked, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404AndWriteNothing_When_TheProjectIsAnotherClients()
    {
        var response = await Api.Cases(lead).CreateJsonRawAsync(
            world.UmbraBanking, CaseBody.NewCase("x", world.UmbraSuite), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.CasesInAsync(world.Umbra, world.UmbraBanking, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCallerBelongsToTheOtherCompany()
    {
        var response = await Api.Cases(outsider).CreateJsonRawAsync(world.Banking, Payload("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer401_When_NoTokenIsSent()
    {
        var response = await Api.Cases(string.Empty).CreateJsonRawAsync(world.Banking, Payload("x"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Keys_Should_BeTcOne_When_ItIsTheFirstCaseOfACompany()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("First"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Key, Is.EqualTo("TC-1"));
    }

    [Test]
    public async Task Keys_Should_AdvanceAcrossProjects_When_TheCounterIsPerCompany()
    {
        var inBanking = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Banking"), null, HttpStatusCode.Created, Cancellation);
        var inMobile = await Api.Cases(lead).CreateJsonAsync(
            world.Mobile, CaseBody.NewCase("Mobile", world.MobileSuite), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(inBanking.Key, Is.EqualTo("TC-1"));
            Assert.That(inMobile.Key, Is.EqualTo("TC-2"), "two cases in one company must not both be TC-1: the key is what a client pastes into a ticket");
        });
    }

    [Test]
    public async Task Keys_Should_StartAtTcOneAgain_When_AnotherCompanyCreates()
    {
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Acme one"), null, HttpStatusCode.Created, Cancellation);
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Acme two"), null, HttpStatusCode.Created, Cancellation);

        var theirs = await Api.Cases(outsider).CreateJsonAsync(
            world.UmbraBanking, CaseBody.NewCase("Theirs", world.UmbraSuite), null, HttpStatusCode.Created, Cancellation);

        Assert.That(theirs.Key, Is.EqualTo("TC-1"), "a shared counter would tell one client how many cases another has written");
    }

    [Test]
    public async Task Keys_Should_StoreKeySeqAsTheNumericPartOfTheKey_When_CasesAreCreated()
    {
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("First"), null, HttpStatusCode.Created, Cancellation);
        await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Second"), null, HttpStatusCode.Created, Cancellation);

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);

        Assert.That(
            rows.Select(row => (row.Key, row.KeySeq)),
            Is.EqualTo(new[] { ("TC-1", 1L), ("TC-2", 2L) }),
            "TC-10000 sorts before TC-9999 as text, so every sort resolves on key_seq and the two must agree on every row");
    }

    [Test]
    public async Task Keys_Should_NeverRepeat_When_ManyCasesAreCreated()
    {
        for (var index = 0; index < 6; index++)
        {
            await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload($"Case {index}"), null, HttpStatusCode.Created, Cancellation);
        }

        var rows = await CaseWrites.CasesInAsync(world.Acme, world.Banking, Cancellation);

        Assert.That(rows.Select(row => row.Key), Is.EqualTo(new[] { "TC-1", "TC-2", "TC-3", "TC-4", "TC-5", "TC-6" }));
    }

    [Test]
    public async Task Keys_Should_NotBeBurned_When_ACreateIsRefused()
    {
        foreach (var title in new[] { " ", string.Empty })
        {
            var refused = await Api.Cases(lead).CreateJsonRawAsync(world.Banking, Payload(title), null, Cancellation);
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        }

        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("At last"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Key, Is.EqualTo("TC-1"), "numbers are never recycled, so allocating before validating would leave a permanent hole for every typo");
    }

    [Test]
    public async Task VersionOne_Should_BeWrittenWithTheCase_When_ACaseIsCreated()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Versioned"), null, HttpStatusCode.Created, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1 }));
        });
    }

    [Test]
    public async Task VersionOne_Should_NotBeNumberedTwo_When_ACaseIsCreated()
    {
        // current_version_no is NOT NULL DEFAULT 1, so the edit path's decide() answers 1 + 1: reusing it would give every case in
        // the product a missing first version, indistinguishable from the pre-versioning gap.
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Numbered"), null, HttpStatusCode.Created, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);

        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task VersionOne_Should_MakeTheNextEditVersionTwo_When_TheCaseIsEditedAfterCreate()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Original"), null, HttpStatusCode.Created, Cancellation);

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, created.Id, Payload("Edited"), null, HttpStatusCode.OK, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);
        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 2, 1 }), "the created case's history is gapless");
    }

    [Test]
    public async Task VersionOne_Should_WriteNoSecondVersion_When_TheCreatedContentIsSavedUnchanged()
    {
        // initial() hashes the same normalized edit that decide() hashes: a create that hashed something else would make the first
        // edit after every create look like a change.
        var payload = Payload("Stable");
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, payload, null, HttpStatusCode.Created, Cancellation);

        await Api.Cases(lead).UpdateJsonAsync(world.Banking, created.Id, payload, null, HttpStatusCode.OK, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);
        Assert.That(versions.Select(version => version.VersionNo), Is.EqualTo(new[] { 1 }));
    }

    [Test]
    public async Task VersionOne_Should_RecordItsAuthorAndComment_When_TheCaseIsCreatedWithAComment()
    {
        var payload = Payload("Documented").With("changeComment", "Imported from the migration spreadsheet");

        var created = await Api.Cases(engineer).CreateJsonAsync(world.Banking, payload, null, HttpStatusCode.Created, Cancellation);

        var versions = await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation);
        Assert.That(versions, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(versions[0].CreatedBy, Is.EqualTo(world.Engineer));
            Assert.That(versions[0].ChangeComment, Is.EqualTo("Imported from the migration spreadsheet"));
            Assert.That(versions[0].Pinned, Is.False, "nothing pins yet: test_execution has no writer, so false is honest, not a placeholder");
        });
    }

    [Test]
    public async Task VersionOne_Should_SnapshotTheWholeResolvedCase_When_ACaseIsCreated()
    {
        var created = await Api.Cases(lead).CreateJsonAsync(world.Banking, Payload("Snapshot me"), null, HttpStatusCode.Created, Cancellation);

        var snapshot = (await CaseWrites.VersionsOfAsync(world.Acme, created.Id, Cancellation))[0].Snapshot;

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Title, Is.EqualTo("Snapshot me"));
            Assert.That(snapshot.Key, Is.EqualTo("TC-1"));
            Assert.That(snapshot.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(snapshot.StepCount, Is.EqualTo(2));
            Assert.That(snapshot.Has("preconditions"), Is.True);
        });
    }

    private CaseBody Payload(string title) => CaseBody.NewCase(title, world.Refunds);
}
