using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Media;

/// <summary>
/// AC1, AC3 (the claim on Create), AC4, AC8, AC13, AC18 and the claim by id of AC15 and AC16 of <c>docs/specs/2026-12-12-media-on-issues-and-comments-design.md</c>:
/// drafts, the claim by a saved text or by id, and an issue's list of files (TP-006, TP-013 to TP-016, TP-026 and TP-029 for a
/// draft upload, TP-055, TP-064, TP-067 for claim ids).
/// </summary>
[TestFixture]
public sealed class IssueFilesTests : MediaTest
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

    [Test, Category("AC1"), Category("TP-006")]
    public async Task Should_StoreADraftNothingServes_When_AMemberUploadsAFile()
    {
        var draft = await Flow.DraftAsync(World.Member.Session);

        var row = await MediaRows.AttachmentAsync(World.Company, draft.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(draft.Filename, Is.EqualTo("shot.png"));
            Assert.That(draft.ContentType, Is.EqualTo("image/png"));
            Assert.That(draft.SizeBytes, Is.EqualTo(11));
            Assert.That(draft.Url, Is.Empty);
            Assert.That(draft.UploadedBy?.Id, Is.EqualTo(World.Member.Id));
            Assert.That(row?.OwnerType, Is.EqualTo("DRAFT"));
            Assert.That(row?.OwnerId, Is.EqualTo(World.Member.Id));
            Assert.That(row?.ProjectId, Is.EqualTo(World.Project));
        });
    }

    [Test, Category("AC1"), Category("TP-006"), Category("TP-013")]
    public async Task Should_ShowTheFileToAColleague_When_TheDescriptionNamingItIsSaved()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);

        var saved = await Api.Issues(World.Member.Session)
            .UpdateAsync(key, new CaseBody().With("description", MediaText.Reference(draft)), Cancellation);

        var read = await Api.Issues(World.Colleague.Session).GetAsync(key, Cancellation);
        var served = await Api.IssueFiles(World.Colleague.Session).ContentRawAsync(key, draft.Id, null, Cancellation);
        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(saved.Attachments.Select(file => file.Url), Is.EqualTo(new[] { $"/api/v1/issues/{key}/attachments/{draft.Id:D}/content" }));
            Assert.That(read.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(read.Description, Is.EqualTo(MediaText.Reference(draft)));
            Assert.That(served.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello world")));
        });
    }

    [Test, Category("AC1"), Category("TP-006"), Category("TP-013")]
    public async Task Should_ShowTheFileOnTheComment_When_ACommentNamingItIsPosted()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);

        var posted = await Api.Issues(World.Member.Session).CommentAsync(key, MediaText.Reference(draft), Cancellation);

        var thread = await Api.Issues(World.Colleague.Session).CommentsAsync(key, Cancellation);
        var served = await Api.IssueFiles(World.Colleague.Session).ContentRawAsync(key, draft.Id, null, Cancellation);
        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(posted.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(thread.Single().Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(served.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello world")));
        });
    }

    [Test, Category("AC3"), Category("TP-013")]
    public async Task Should_PutTheFileOnTheIssue_When_ANewIssueIsCreatedNamingItsDraft()
    {
        var draft = await Flow.DraftAsync(World.Member.Session);
        var typeId = await TrackerRows.TypeIdAsync(World.Company, World.Project, "Story", Cancellation);

        var created = await Api.Issues(World.Member.Session).CreateAsync(
            IssueBodies.New(World.Project, typeId, "Checkout fails").With("description", MediaText.Reference(draft)), Cancellation);

        var issueId = await TrackerRows.IssueIdAsync(World.Company, created.Key, Cancellation);
        var row = await MediaRows.AttachmentAsync(World.Company, draft.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(created.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(row?.OwnerType, Is.EqualTo("ISSUE"));
            Assert.That(row?.OwnerId, Is.EqualTo(issueId));
        });
    }

    [Category("AC18"), Category("TP-014")]
    [TestCaseSource(typeof(ForeignFileRows), nameof(ForeignFileRows.NotTheCallersDraft))]
    public async Task Should_ClaimOnlyTheCallersDraft_When_ASavedTextNamesAnotherFileToo(Func<MediaFlow, Task<Guid>> foreignFile)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var own = await Flow.DraftAsync(World.Member.Session);
        var foreign = await foreignFile(Flow);
        var before = await MediaRows.AttachmentAsync(World.Company, foreign, Cancellation);

        var response = await Api.Issues(World.Member.Session).UpdateRawAsync(
            key, new CaseBody().With("description", $"{MediaText.Reference(own)} {MediaText.Reference(foreign)}"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var after = await MediaRows.AttachmentAsync(World.Company, foreign, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Issue>(response).Attachments.Select(file => file.Id), Is.EqualTo(new[] { own.Id }));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Category("AC16"), Category("AC18"), Category("TP-015")]
    [TestCaseSource(typeof(ForeignFileRows), nameof(ForeignFileRows.NotTheCallersDraft))]
    public async Task Should_Answer409AndAttachNothing_When_OneClaimedIdIsNotTheCallersDraft(Func<MediaFlow, Task<Guid>> foreignFile)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var own = await Flow.DraftAsync(World.Member.Session);
        var foreign = await foreignFile(Flow);
        var before = await MediaRows.AttachmentAsync(World.Company, foreign, Cancellation);

        var response = await Api.IssueFiles(World.Member.Session).AttachRawAsync(key, [own.Id, foreign], Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);
        var mine = await MediaRows.AttachmentAsync(World.Company, own.Id, Cancellation);
        var after = await MediaRows.AttachmentAsync(World.Company, foreign, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("not-your-draft"));
            Assert.That(issue.Attachments, Is.Empty);
            Assert.That(mine?.OwnerType, Is.EqualTo("DRAFT"));
            Assert.That(after, Is.EqualTo(before));
        });
    }

    [Test, Category("AC16"), Category("TP-015")]
    public async Task Should_AttachEveryDraft_When_AllTheIdsAreTheCallers()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var first = await Flow.DraftAsync(World.Member.Session, "first.png");
        var second = await Flow.DraftAsync(World.Member.Session, "second.png");

        var issue = await Api.IssueFiles(World.Member.Session).AttachAsync(key, [first.Id, second.Id], Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issue.Attachments.Select(file => file.Id), Is.EquivalentTo(new[] { first.Id, second.Id }));
            Assert.That(issue.Attachments.Select(file => file.CommentId), Is.All.Null);
        });
    }

    [Test, Category("AC16"), Category("TP-015")]
    public async Task Should_Answer409_When_ASucceededClaimIsSentAgain()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);
        await Api.IssueFiles(World.Member.Session).AttachAsync(key, [draft.Id], Cancellation);

        var again = await Api.IssueFiles(World.Member.Session).AttachRawAsync(key, [draft.Id], Cancellation);

        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), again.Content);
        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(again).Type, Is.EqualTo("not-your-draft"));
            Assert.That(issue.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
        });
    }

    [Test, Category("AC8"), Category("TP-016")]
    public async Task Should_KeepTheFileOnTheIssue_When_ItsLineIsCutFromTheDescription()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);
        var issues = Api.Issues(World.Member.Session);
        await issues.UpdateAsync(key, new CaseBody().With("description", MediaText.Reference(draft)), Cancellation);

        var saved = await issues.UpdateAsync(key, new CaseBody().With("description", "No picture any more."), Cancellation);

        var served = await Api.IssueFiles(World.Member.Session).ContentRawAsync(key, draft.Id, null, Cancellation);
        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
        Assert.Multiple(() =>
        {
            Assert.That(saved.Attachments.Select(file => file.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(served.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes("hello world")));
        });
    }

    [Test, Category("AC1"), Category("AC8"), Category("TP-055")]
    public async Task Should_ListTheIssuesAndItsCommentsFilesOldestFirst_When_BothHaveSome()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var onIssue = await Flow.AttachedAsync(World.Member.Session, key, "description.png");
        var first = await Flow.CommentWithFileAsync(World.Member.Session, key, "first-comment.txt");
        var second = await Flow.CommentWithFileAsync(World.Colleague.Session, key, "second-comment.txt");
        var plain = await Api.Issues(World.Member.Session).CommentAsync(key, "No file here.", Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.Company, second.FileId, TargetNow.AddMinutes(-60), Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.Company, onIssue.Id, TargetNow.AddMinutes(-50), Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.Company, first.FileId, TargetNow.AddMinutes(-40), Cancellation);

        var issue = await Api.Issues(World.Member.Session).GetAsync(key, Cancellation);

        var thread = await Api.Issues(World.Member.Session).CommentsAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                issue.Attachments.Select(file => (file.Filename, file.CommentId)),
                Is.EqualTo(new (string, Guid?)[]
                {
                    ("second-comment.txt", second.CommentId),
                    ("description.png", null),
                    ("first-comment.txt", first.CommentId),
                }));
            Assert.That(
                thread.Single(comment => comment.Id == first.CommentId).Attachments.Select(file => file.Filename),
                Is.EqualTo(new[] { "first-comment.txt" }));
            Assert.That(
                thread.Single(comment => comment.Id == second.CommentId).Attachments.Select(file => file.Filename),
                Is.EqualTo(new[] { "second-comment.txt" }));
            Assert.That(thread.Single(comment => comment.Id == plain.Id).Attachments, Is.Empty);
        });
    }

    [Test, Category("AC1"), Category("TP-064")]
    public async Task Should_GiveTheDraftToExactlyOneComment_When_TwoNamingItArePostedAtOnce()
    {
        var first = await Flow.IssueAsync(World.Member.Session);
        var second = await Flow.IssueAsync(World.Member.Session);
        var draft = await Flow.DraftAsync(World.Member.Session);
        await using var held = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, draft.Id, "UPDATE attachment SET filename = filename WHERE id = @run", Cancellation);
        var issues = Api.Issues(World.Member.Session);

        var posts = Task.WhenAll(
            issues.CommentRawAsync(first, MediaText.Reference(draft), Cancellation),
            issues.CommentRawAsync(second, MediaText.Reference(draft), Cancellation));
        await held.AwaitWaitersAsync(2, posts, Cancellation);
        await held.CommitAsync(Cancellation);
        var answers = await posts;

        Assert.That(
            answers.Select(answer => answer.StatusCode),
            Is.EqualTo(new[] { HttpStatusCode.Created, HttpStatusCode.Created }),
            answers[0].Content);
        var claimants = answers
            .Select(ApiClient.Deserialize<IssueComment>)
            .Where(comment => comment.Attachments.Any(file => file.Id == draft.Id))
            .Select(comment => comment.Id)
            .ToList();
        var row = await MediaRows.AttachmentAsync(World.Company, draft.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(claimants, Has.Count.EqualTo(1));
            Assert.That(claimants, Does.Contain(row?.OwnerId));
        });
    }

    [Category("AC15"), Category("TP-067")]
    [TestCase(0)]
    [TestCase(21)]
    public async Task Should_Answer400OnDraftIds_When_TheNumberOfIdsIsOutOfRange(int count)
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var ids = Enumerable.Range(0, count).Select(_ => Ids.NewId()).ToList();

        var response = await Api.IssueFiles(World.Member.Session).AttachRawAsync(key, ids, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "draftIds" }));
    }

    [Test, Category("AC15"), Category("TP-067")]
    public async Task Should_AttachAllTwenty_When_TwentyIdsAreSent()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var drafts = await Flow.DraftsAsync(World.Member.Session, 20);

        var issue = await Api.IssueFiles(World.Member.Session).AttachAsync(key, drafts, Cancellation);

        Assert.That(issue.Attachments.Select(file => file.Id), Is.EquivalentTo(drafts));
    }

    [Test, Category("AC4"), Category("TP-026")]
    public async Task Should_TakeADraft_When_ItIsExactly100MB()
    {
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed);

        var response = await Api.Uploads(World.Member.Session)
            .DraftRawAsync(World.Project, "recording.mp4", "video/mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(ApiClient.Deserialize<Attachment>(response).SizeBytes, Is.EqualTo(104_857_600));
    }

    [Test, Category("AC4"), Category("TP-026")]
    public async Task Should_Answer413AndStoreNothing_When_ADraftIsOneByteOver100MB()
    {
        using var content = new GeneratedFileStream(GeneratedFileStream.LargestAllowed + 1);

        var response = await Api.Uploads(World.Member.Session)
            .DraftRawAsync(World.Project, "recording.mp4", "video/mp4", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge), response.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("100 MB"));
            Assert.That(rows, Is.Empty);
            Assert.That(StoredFiles.Of(Suite.App.StorageDirectory, World.Company), Is.Empty);
        });
    }

    [Test, Category("AC13"), Category("TP-029")]
    public async Task Should_Answer507AndStoreNothing_When_ADraftWouldBreachTheDiskFloor()
    {
        var session = fullDisk.SessionFor(
            World.Member, await Identity.PermissionVersionAsync(World.Member.Id, Cancellation), Ids.NewId());
        using var client = fullDisk.NewClient();
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("hello world"));
        var before = fullDisk.StoredFileCount();

        var response = await client.Uploads(session)
            .DraftRawAsync(World.Project, "shot.png", "image/png", content, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InsufficientStorage), response.Content);
        var rows = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("disk-nearly-full"));
            Assert.That(rows, Is.Empty);
            Assert.That(fullDisk.StoredFileCount(), Is.EqualTo(before));
        });
    }
}
