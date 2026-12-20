using System.Net;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC9 and AC12 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: who removes a file and what goes with
/// it, and what deleting an issue takes (TP-017, TP-018, TP-022).
/// </summary>
[TestFixture]
public sealed class FileRemovalTests : MediaTest
{
    [Category("AC9"), Category("TP-017")]
    [TestCaseSource(typeof(FileRemovalRows), nameof(FileRemovalRows.Allowed))]
    public async Task Should_RemoveTheFile_When_TheCallerMay(Func<MediaFlow, Task<(string Uploader, string Remover)>> tokens)
    {
        var (uploader, remover) = await tokens(Flow);
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(uploader, key);

        var response = await Api.IssueFiles(remover).RemoveRawAsync(key, file.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);
        var row = await MediaRows.AttachmentAsync(World.Company, file.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Attachments, Is.Empty);
            Assert.That(row, Is.Null);
        });
    }

    [Category("AC9"), Category("TP-017")]
    [TestCaseSource(typeof(FileRemovalRows), nameof(FileRemovalRows.Refused))]
    public async Task Should_Answer403AndKeepTheFile_When_TheCallerMayNot(Func<MediaFlow, Task<(string Uploader, string Remover)>> tokens)
    {
        var (uploader, remover) = await tokens(Flow);
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(uploader, key);

        var response = await Api.IssueFiles(remover).RemoveRawAsync(key, file.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var row = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(stored => stored.Id == file.Id);
        Assert.That(Blobs.Exists(row.StorageKey), Is.True);
    }

    [Test, Category("AC9"), Category("TP-017")]
    public async Task Should_AttachTheFile_When_TheCallerIsACiCredential()
    {
        var credential = await Flow.CiCredentialAsync();
        var key = await Flow.IssueAsync(World.Member.Session);

        var file = await Flow.AttachedAsync(credential, key, "build.log", "text/plain");

        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);
        Assert.That(issue.Attachments.Select(listed => listed.Id), Is.EqualTo(new[] { file.Id }));
    }

    [Test, Category("AC9"), Category("TP-018")]
    public async Task Should_TakeTheRowAndTheBytes_When_AFileIsRemoved()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);
        var stored = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(row => row.Id == file.Id);
        var existed = Blobs.Exists(stored.StorageKey);

        var response = await Api.IssueFiles(World.Member.Session).RemoveRawAsync(key, file.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, file.Id, null, Cancellation);
        var row = await MediaRows.AttachmentAsync(World.Company, file.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(existed, Is.True);
            Assert.That(Blobs.Exists(stored.StorageKey), Is.False);
            Assert.That(row, Is.Null);
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test, Category("AC9"), Category("TP-018")]
    public async Task Should_NameTheFileInTheAuditTrail_When_ItIsRemoved()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key, "signed-off.pdf", "application/pdf");
        var before = (await MediaRows.AuditAsync(World.Company, Cancellation)).Select(line => line.Id).ToHashSet();

        var response = await Api.IssueFiles(World.Manager.Session).RemoveRawAsync(key, file.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var written = (await MediaRows.AuditAsync(World.Company, Cancellation))
            .Where(line => !before.Contains(line.Id) && line.Changes.Contains("signed-off.pdf", StringComparison.Ordinal))
            .ToList();
        Assert.That(written, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(written[0].ActorUserId, Is.EqualTo(World.Manager.Id));
            Assert.That(written[0].ProjectId, Is.EqualTo(World.Project));
        });
    }

    [Test, Category("AC9"), Category("TP-017")]
    public async Task Should_RemoveACommentsFile_When_AManagerRemovesItThroughTheIssue()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var comment = await Flow.CommentWithFileAsync(World.Member.Session, key);

        var response = await Api.IssueFiles(World.Manager.Session).RemoveRawAsync(key, comment.FileId, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var thread = await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation);
        var row = await MediaRows.AttachmentAsync(World.Company, comment.FileId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(thread.Single().Id, Is.EqualTo(comment.CommentId));
            Assert.That(thread.Single().Attachments, Is.Empty);
            Assert.That(row, Is.Null);
        });
    }

    [Test, Category("AC9"), Category("TP-017")]
    public async Task Should_Answer404AndKeepTheFile_When_ItIsRemovedUnderAnotherIssuesKey()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var other = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);

        var response = await Api.IssueFiles(World.Manager.Session).RemoveRawAsync(other, file.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await MediaRows.AttachmentAsync(World.Company, file.Id, Cancellation), Is.Not.Null);
    }

    [Test, Category("AC12"), Category("TP-022")]
    public async Task Should_TakeItsFilesAndItsCommentsFiles_When_AnIssueIsDeleted()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);
        var comment = await Flow.CommentWithFileAsync(World.Member.Session, key);
        var stored = await MediaRows.AttachmentsAsync(World.Company, Cancellation);

        var response = await Api.Issues(World.Member.Session).DeleteRawAsync(key, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var left = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Select(row => row.Id), Is.EquivalentTo(new[] { file.Id, comment.FileId }));
            Assert.That(left, Is.Empty);
            Assert.That(stored.Select(row => Blobs.Exists(row.StorageKey)), Is.All.False);
        });
    }

    [Test, Category("AC12"), Category("TP-022")]
    public async Task Should_KeepEveryFile_When_TheDeleteIsRefusedForChildren()
    {
        var epic = await Flow.EpicAsync();
        await Flow.ChildStoryAsync(epic);
        var file = await Flow.AttachedAsync(World.Member.Session, epic);

        var response = await Api.Issues(World.Member.Session).DeleteRawAsync(epic, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var row = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single(stored => stored.Id == file.Id);
        Assert.That(Blobs.Exists(row.StorageKey), Is.True);
    }
}
