using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC4 and AC13 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c> on the upload paths that existed before
/// this feature (TP-025, and TP-029 for case files). Drafts and upload links are in <see cref="IssueFilesTests"/> and
/// <see cref="UploadLinkAcceptanceTests"/> (plan 035 D27). The AC4 tests pass since B1 raised the limit.
/// </summary>
[TestFixture]
public sealed class LimitAndDiskTests : MediaTest
{
    private StorageHost fullDisk = null!;

    [OneTimeSetUp]
    public void StartTheFullDiskHost()
    {
        fullDisk = StorageHost.Full(Suite.Postgres.AppConnectionStringPooled);
    }

    [OneTimeTearDown]
    public async Task StopTheFullDiskHost()
    {
        await fullDisk.DisposeAsync();
    }

    [Test, Category("AC4"), Category("TP-025")]
    public async Task Should_TakeAFileOfExactly100MB_When_ItGoesOnACase()
    {
        var testCase = await Flow.CaseAsync(World.Company, World.Project, 1);
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.Cases(World.Member.Session)
            .AttachStreamRawAsync(World.Project, testCase, "recording.mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Attachment>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-025")]
    public async Task Should_TakeAFileOfExactly100MB_When_ItIsEvidenceOnARun()
    {
        var execution = await Flow.ExecutionAsync();
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.Runs(World.Member.Session).AttachEvidenceStreamRawAsync(
            World.Project, execution.RunId, execution.ExecutionId, "recording.mp4", content, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Evidence>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-025")]
    public async Task Should_TakeAFileOfExactly100MB_When_ItIsEvidenceOnAStep()
    {
        var execution = await Flow.ExecutionAsync();
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.Runs(World.Member.Session).AttachEvidenceStreamRawAsync(
            World.Project, execution.RunId, execution.ExecutionId, "recording.mp4", content, execution.StepId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Evidence>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-025")]
    public async Task Should_TakeAFileOfExactly100MB_When_ItGoesOnADocumentationPage()
    {
        var page = await Api.DocPages(World.Member.Session)
            .CreateAsync(World.Project, "Runbook", ["How the recording is made."], Cancellation);
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.DocPageAttachments(World.Member.Session)
            .AttachStreamRawAsync(World.Project, page.Id, "recording.mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Attachment>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-025")]
    public async Task Should_TakeAFileOfExactly100MB_When_ItIsAnArtifact()
    {
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.Artifacts(World.Member.Session).UploadStreamRawAsync(
            World.Project, ArtifactBodies.ProjectUpload("Recording", "Release walkthrough"), "recording.mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Artifact>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC13"), Category("TP-029")]
    public async Task Should_Answer507AndStoreNothing_When_ACaseFileWouldBreachTheDiskFloor()
    {
        var testCase = await Flow.CaseAsync(World.Company, World.Project, 1);
        var session = fullDisk.SessionFor(
            World.Member, await Identity.PermissionVersionAsync(World.Member.Id, Cancellation), Ids.NewId());
        using var client = fullDisk.NewClient();
        var before = fullDisk.StoredFileCount();

        var response = await client.Cases(session).AttachRawAsync(World.Project, testCase, "notes.txt", "hello", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InsufficientStorage), response.Content);
        var rows = await CaseWrites.AttachmentsOfAsync(World.Company, testCase, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("disk-nearly-full"));
            Assert.That(rows, Is.Empty);
            Assert.That(fullDisk.StoredFileCount(), Is.EqualTo(before));
        });
    }
}
