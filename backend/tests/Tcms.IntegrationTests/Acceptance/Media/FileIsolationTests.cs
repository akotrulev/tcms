using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC18 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>: a file is not reached from another company,
/// without a grant, or through an address that is not its own (TP-058, TP-059).
/// </summary>
[TestFixture]
public sealed class FileIsolationTests : MediaTest
{
    [Category("AC18"), Category("TP-058")]
    [TestCaseSource(typeof(FileIsolationRows), nameof(FileIsolationRows.HiddenFiles))]
    public async Task Should_Answer404_When_TheFileIsNotTheCallersToSee(Func<MediaFlow, Task<(string Token, string Key, Guid FileId)>> address)
    {
        var (token, key, fileId) = await address(Flow);

        var served = await Api.IssueFiles(token).ContentRawAsync(key, fileId, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), served.Content);
    }

    [Test, Category("AC18"), Category("TP-058")]
    public async Task Should_Answer401_When_TheDownloadIsAnonymous()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var file = await Flow.AttachedAsync(World.Member.Session, key);

        var served = await Api.IssueFiles(string.Empty).ContentRawAsync(key, file.Id, null, Cancellation);

        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), served.Content);
    }

    [Category("AC18"), Category("TP-058")]
    [TestCaseSource(typeof(StrangerRows), nameof(StrangerRows.CannotSeeMedia))]
    public async Task Should_Answer404AndStoreNothing_When_UploadingIntoAProjectTheCallerCannotSee(Func<MediaWorld, MediaPerson> who)
    {
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("hello world"));

        var response = await Api.Uploads(who(World).Session)
            .DraftRawAsync(World.Project, "shot.png", "image/png", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        Assert.That(await MediaRows.AttachmentsAsync(World.Company, Cancellation), Is.Empty);
    }

    [Category("AC18"), Category("TP-059")]
    [TestCaseSource(typeof(StrangerRows), nameof(StrangerRows.CannotSeeMedia))]
    public async Task Should_Answer404AndAttachNothing_When_ClaimingOnAnIssueTheCallerCannotSee(Func<MediaWorld, MediaPerson> who)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);

        var response = await Api.IssueFiles(who(World).Session).AttachRawAsync(key, [draft.Id], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        var row = await MediaRows.AttachmentAsync(World.Company, draft.Id, Cancellation);
        Assert.That(row?.OwnerType, Is.EqualTo("DRAFT"));
    }

    [Category("AC18"), Category("TP-059")]
    [TestCaseSource(typeof(FileIsolationRows), nameof(FileIsolationRows.ForeignFiles))]
    public async Task Should_LeaveItOut_When_ATextNamesAForeignFile(Func<MediaFlow, Task<(Guid CompanyId, Guid FileId)>> foreignFile)
    {
        var (companyId, fileId) = await foreignFile(Flow);
        var key = await Flow.IssueAsync(World.Colleague.Session);
        var own = await Flow.DraftAsync(World.Colleague.Session);
        var before = await MediaRows.AttachmentAsync(companyId, fileId, Cancellation);

        var response = await Api.Issues(World.Colleague.Session).UpdateRawAsync(
            key, new CaseBody().With("description", $"{MediaText.Reference(own)} {MediaText.Reference(fileId)}"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var after = await MediaRows.AttachmentAsync(companyId, fileId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Issue>(response).Attachments.Select(file => file.Id), Is.EqualTo(new[] { own.Id }));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Category("AC18"), Category("TP-059")]
    [TestCaseSource(typeof(FileIsolationRows), nameof(FileIsolationRows.ForeignFiles))]
    public async Task Should_Answer409AndAttachNothing_When_AForeignFileIsClaimed(Func<MediaFlow, Task<(Guid CompanyId, Guid FileId)>> foreignFile)
    {
        var (companyId, fileId) = await foreignFile(Flow);
        var key = await Flow.IssueAsync(World.Colleague.Session);
        var before = await MediaRows.AttachmentAsync(companyId, fileId, Cancellation);

        var response = await Api.IssueFiles(World.Colleague.Session).AttachRawAsync(key, [fileId], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var issue = await Api.Issues(World.Colleague.Session).GetAsync(key, Cancellation);
        var after = await MediaRows.AttachmentAsync(companyId, fileId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(issue.Attachments, Is.Empty);
            Assert.That(after, Is.EqualTo(before));
        });
    }
}
