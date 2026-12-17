using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>/projects/{projectId}/cases/{caseId}/attachments</c> — the owner <c>V1</c> declared and nothing wrote, and the OWN arm that is absent. Ported from
/// <c>backend/src/test/java/com/tcms/repository/CaseAttachmentEndpointTest.java</c>, one .NET group of tests per Java nested class: <c>Gate_</c>, <c>Scoping_</c>, <c>Detail_</c>
/// and <c>Writes_</c>.
/// </summary>
/// <remarks>
/// What the Java class caught: an authorship arm creeping into the delete (<c>evidence:delete</c> carried one for a Test Engineer until V51, and copying it reads as safer and is
/// incoherent, since <c>case:edit</c> already lets the same person rewrite the lead's whole case); a write that reaches across the three path segments; the bytes outliving the row;
/// a download that invents a permission (there is no <c>attachment:read</c>, so a viewer who can see the case must open its files); and <c>uploadedBy</c> answering null on a
/// successful upload because it was resolved outside the transaction. The upload is the rewrite's first, and a storage root is the harness's (plan 027 D8): <c>TcmsAppFactory</c>
/// sets the three roots to per-run directories, and compose's blob volume is not reachable from here, so a test reads the bytes through the content endpoint where the Java
/// asked its in-process store. Not ported: the two <c>OwnerTypes</c> tests, which read the <c>CHECK</c> out of the database (one compared it with the Java <c>AttachmentOwner</c> enum,
/// a type that does not exist here); both are schema tests that already pass on .NET, and a test that passes before the endpoint exists is not a red-on-501 test of it. Added: the
/// oversize upload the plan names (the Java had none) and the anonymous-401 test for the three operations.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class CaseAttachmentEndpointTests : BothBackendsTest
{
    private const long TenMiB = 10 * 1024 * 1024;

    private CaseAttachmentWorld world = null!;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;
    private string robot = string.Empty;

    private CaseLifecycleWorld Crew => world.Crew;

    [SetUp]
    public async Task SeedTheCases()
    {
        world = await new CaseAttachmentSeeder(Seed).SeedAsync(Cancellation);
        lead = await IssuedSessionAsync(Crew.Lead, Crew.Acme);
        engineer = await IssuedSessionAsync(Crew.Engineer, Crew.Acme);
        viewer = await IssuedSessionAsync(Crew.Viewer, Crew.Acme);
        noGrant = await IssuedSessionAsync(Crew.NoGrant, Crew.Acme);
        robot = await IssuedSessionAsync(Crew.Robot, Crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer201AndServeTheFileBack_When_AnEngineerAttaches()
    {
        var response = await Api.Cases(engineer).AttachBytesRawAsync(
            Crew.Banking, world.CaseA, "acceptance-criteria.pdf", "application/pdf", Encoding.UTF8.GetBytes("%PDF-1.4"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var file = ApiClient.Deserialize<Attachment>(response);
        var served = await Api.Cases(engineer).AttachmentContentRawAsync(Crew.Banking, world.CaseA, file.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(file.Filename, Is.EqualTo("acceptance-criteria.pdf"));
            Assert.That(file.ContentType, Is.EqualTo("application/pdf"));
            Assert.That(file.SizeBytes, Is.EqualTo(8));
            Assert.That(file.UploadedBy!.Id, Is.EqualTo(Crew.Engineer), "resolved through the tenancy filter: outside the transaction it runs with no company, names nobody and nothing throws");
            Assert.That(file.UploadedBy.DisplayName, Is.EqualTo("E. Engineer"));
            Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo(file.Url));
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the Location names something that actually serves bytes");
        });
    }

    [Test]
    public async Task Gate_Should_Answer403AndWriteNothing_When_AViewerAttaches()
    {
        var response = await Api.Cases(viewer).AttachRawAsync(Crew.Banking, world.CaseA, "notes.txt", "x", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation), Is.Empty, "a 403 that wrote the row anyway is worse than either answer alone");
    }

    [Test]
    public async Task Gate_Should_Answer403_When_AutomationServiceAttaches()
    {
        var response = await Api.Cases(robot).AttachRawAsync(Crew.Banking, world.CaseA, "junit.xml", "<testsuite/>", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "the CI credential is the realistic breach: it holds result:submit and nothing that edits a case definition");
    }

    [Test]
    public async Task Gate_Should_LetTheRobotReadTheCaseItCannotEdit_When_ItsAttachIsRefused()
    {
        var response = await Api.Cases(robot).GetRawAsync(Crew.Banking, world.CaseA, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "without this the refusal passes as well against a route that does not exist or a wrong token");
    }

    [Test]
    public async Task Gate_Should_Answer204_When_AnEngineerRemovesAFileALeadAttached()
    {
        var leadsFile = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "lead-spec.pdf", "hello", Cancellation);

        var response = await Api.Cases(engineer).RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, leadsFile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), "there is no OWN arm here: case:edit already lets this person rewrite every step of the lead's case");
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Gate_Should_Answer403AndKeepTheFile_When_AViewerRemoves()
    {
        var file = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "spec.pdf", "hello", Cancellation);

        var response = await Api.Cases(viewer).RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task Gate_Should_ServeTheFileInline_When_AViewerDownloadsIt()
    {
        var file = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "spec.pdf", "hello", Cancellation);

        var served = await Api.Cases(viewer).AttachmentContentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), "there is no attachment:read and there must not be: anyone who may read the case may read what is attached to it");
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(served), Is.EqualTo("hello"));
            Assert.That(ApiClient.Header(served, "Content-Disposition"), Is.EqualTo("inline; filename=\"spec.pdf\""));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404NeverForbidden_When_TheMemberHoldsNoGrant()
    {
        var response = await Api.Cases(noGrant).AttachRawAsync(Crew.Banking, world.CaseA, "x.txt", "x", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a 403 would confirm the project exists to somebody who was never given it");
    }

    [Test]
    public async Task Gate_Should_Answer401OnEveryOperation_When_NoTokenIsSent()
    {
        var anonymous = Api.Cases(string.Empty);
        var file = Ids.NewId();

        var attach = await anonymous.AttachRawAsync(Crew.Banking, world.CaseA, "x.txt", "x", Cancellation);
        var download = await anonymous.AttachmentContentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);
        var remove = await anonymous.RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(attach.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    [Test]
    public async Task Scoping_Should_Answer404AndWriteNothing_When_TheCaseIsInAProjectTheCallerIsNotGranted()
    {
        var response = await Api.Cases(lead).AttachRawAsync(Crew.Locked, world.LockedCase, "x.txt", "x", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.LockedCase, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Scoping_Should_Answer404_When_TheProjectIsGrantedAndTheCaseIsNotInIt()
    {
        var response = await Api.Cases(lead).AttachRawAsync(Crew.Banking, world.LockedCase, "x.txt", "x", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "without the second lookup the attach reaches a case the caller was never given");
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.LockedCase, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Scoping_Should_NotReachAnotherCasesFile_When_TheIdIsRealAndTheCaseIsNot()
    {
        var onB = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseB, "b.txt", "hello", Cancellation);

        var download = await Api.Cases(lead).AttachmentContentRawAsync(Crew.Banking, world.CaseA, onB, Cancellation);
        var remove = await Api.Cases(lead).RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, onB, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an id-only lookup would serve it happily");
            Assert.That(remove.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseB, Cancellation), Has.Count.EqualTo(1), "the refused delete must not have removed it from its real owner");
    }

    [Test]
    public async Task Scoping_Should_Answer404AndWriteNothing_When_TheCaseIsAnotherClients()
    {
        var response = await Api.Cases(lead).AttachRawAsync(Crew.UmbraBanking, world.UmbraCase, "x.txt", "x", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "even with a valid session here");
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Umbra, world.UmbraCase, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Detail_Should_ServeAnEmptyListAndNeverNull_When_TheCaseHasNoFiles()
    {
        var response = await Api.Cases(lead).GetRawAsync(Crew.Banking, world.CaseA, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<TestCase>(response).Attachments, Is.Empty);
            Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Not.Contain("attachments"), "a nullable list hands the SPA two spellings of nothing");
        });
    }

    [Test]
    public async Task Detail_Should_ListFilesOldestFirst_When_TwoPeopleAttach()
    {
        await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "first.txt", "hello", Cancellation);
        await Api.Cases(engineer).AttachAsync(Crew.Banking, world.CaseA, "second.txt", "hello", Cancellation);

        var detail = await Api.Cases(viewer).GetAsync(Crew.Banking, world.CaseA, HttpStatusCode.OK, Cancellation);

        Assert.That(detail.Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "first.txt", "second.txt" }), "created_at order: the panel reads as a history of what somebody added");
        Assert.That(detail.Attachments[1].UploadedBy!.DisplayName, Is.EqualTo("E. Engineer"));
    }

    [Test]
    public async Task Detail_Should_NotRenderAFileOnAnotherCase_When_OneCaseHasOne()
    {
        await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "a.txt", "hello", Cancellation);

        var caseB = await Api.Cases(lead).GetAsync(Crew.Banking, world.CaseB, HttpStatusCode.OK, Cancellation);
        var caseC = await Api.Cases(lead).GetAsync(Crew.Banking, world.CaseC, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(caseB.Attachments, Is.Empty, "a grouping bug in the batch resolve shows up as every case sharing one list");
            Assert.That(caseC.Attachments, Is.Empty);
        });
    }

    [Test]
    public async Task Writes_Should_TakeTheBytesWithTheRow_When_AFileIsRemoved()
    {
        var file = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "private.pdf", "hello", Cancellation);
        var served = await Api.Cases(lead).AttachmentContentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        var removed = await Api.Cases(lead).RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the bytes were there to be taken");
        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        var again = await Api.Cases(lead).AttachmentContentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);
        var rows = await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(rows, Is.Empty, "a hard delete, not a soft one");
            Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Writes_Should_KeepNothingTheClientSentInTheStorageKey_When_TheFilenameIsAPath()
    {
        var file = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "../../../etc/passwd", "hello", Cancellation);

        var stored = (await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation)).Single(row => row.Id == file);
        var detail = await Api.Cases(lead).GetAsync(Crew.Banking, world.CaseA, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(stored.StorageKey, Does.StartWith($"{Crew.Acme}/{world.CaseA}/"), "the whole traversal defence: the filename is a column and never part of a path");
            Assert.That(stored.StorageKey, Does.Not.Contain(".."));
            Assert.That(stored.StorageKey, Does.Not.Contain("passwd"));
            Assert.That(detail.Attachments[0].Filename, Is.EqualTo("passwd"), "reduced to its last segment anyway, because a string that looks like a path invites the next reader to use it as one");
        });
    }

    [Test]
    public async Task Writes_Should_Answer400OnTheFileField_When_ThePartIsEmpty()
    {
        var response = await Api.Cases(lead).AttachBytesRawAsync(Crew.Banking, world.CaseA, "empty.txt", "text/plain", [], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Body(response), Does.Contain("file"));
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation), Is.Empty, "not a zero-byte attachment");
    }

    [Test]
    public async Task Writes_Should_GiveTheGenericContentType_When_TheClientSendsNone()
    {
        var file = await Api.Cases(lead).AttachBytesAsync(
            Crew.Banking, world.CaseA, "blob", null, Encoding.UTF8.GetBytes("x"), HttpStatusCode.Created, Cancellation);

        Assert.That(file.ContentType, Is.EqualTo("application/octet-stream"), "content_type is not null, and guessing from the extension would state a type nobody claimed");
    }

    [Test]
    public async Task Writes_Should_RefuseTheFile_When_ItIsOverTheLimit()
    {
        var response = await Api.Cases(lead).AttachBytesRawAsync(
            Crew.Banking, world.CaseA, "too-big.bin", "application/octet-stream", new byte[TenMiB + 1], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), response.Content);
        Assert.That(await CaseWrites.AttachmentsOfAsync(Crew.Acme, world.CaseA, Cancellation), Is.Empty);
    }

    [Test]
    public async Task Writes_Should_KeepTheFilenameInTheTrail_When_TheDeleteDestroysEverythingElse()
    {
        var file = await Api.Cases(lead).AttachAsync(Crew.Banking, world.CaseA, "signed-off.pdf", "hello", Cancellation);
        var removed = await Api.Cases(lead).RemoveAttachmentRawAsync(Crew.Banking, world.CaseA, file, Cancellation);

        Assert.That(removed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), removed.Content);
        var actions = await CaseWrites.AuditActionsAsync(Crew.Acme, Cancellation);
        var rows = await CaseWrites.AuditRowsAsync(Crew.Acme, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(actions, Is.EqualTo(new[] { "case.attachment.add", "case.attachment.remove" }));
            Assert.That(rows.Single(row => row.Action == "case.attachment.remove").Changes, Does.Contain("signed-off.pdf"), "once the row and the bytes are gone this line is the only surviving statement that the file existed");
        });
    }
}
