using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The files of a verdict (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC2, with AC18 and AC22 where a file is
/// removed or asked for): claimed from the note's drafts and served and removed through the issue's attachment paths.
/// </summary>
public sealed class VerdictEvidenceTests : VerdictTest
{
    private static MediaProbe Attachments => new(Suite.OwnerConnectionString);

    [Test, Category("AC2"), Category("TP-021")]
    public async Task Should_ClaimTheDraftsAndServeThemThroughTheIssue_When_ANoteNamesThem()
    {
        var key = (await VerdictCutAsync(1))[0];
        var shot = await VerdictDraftAsync(World.Member, "shot.png", "image/png");
        var log = await VerdictDraftAsync(World.Member, "log.txt", "text/plain");
        var note = $"Receipt total is wrong\n\n![shot](attachment:{shot:D})\n\nThe log:\n\n[log.txt](attachment:{log:D})";

        var row = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed(note), Cancellation);
        var history = await VerdictHistoryAsync(key);
        var files = Api.IssueFiles(World.Manager.Token);
        var whole = await files.ContentRawAsync(key, shot, null, Cancellation);
        var part = await files.ContentRawAsync(key, shot, "bytes=0-4", Cancellation);
        var issue = await Api.Issues(World.Member.Token).GetAsync(key, Cancellation);

        Assert.That(history, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(row.Verdict?.FileCount, Is.EqualTo(2));
            Assert.That(row.Verdict?.Note, Is.EqualTo(note), "each file stays where it was put");
            Assert.That(history[0].Attachments.Select(file => file.Id), Is.EqualTo(new[] { shot, log }), "oldest upload first");
            Assert.That(history[0].Attachments.Select(file => file.Filename), Is.EqualTo(new[] { "shot.png", "log.txt" }));
            Assert.That(
                history[0].Attachments.Select(file => file.Url),
                Is.EqualTo(new[] { $"/api/v1/issues/{key}/attachments/{shot:D}/content", $"/api/v1/issues/{key}/attachments/{log:D}/content" }));
            Assert.That(history[0].Attachments.Select(file => file.UploadedBy?.Id), Is.All.EqualTo(World.Member.Id));
            Assert.That(whole.StatusCode, Is.EqualTo(HttpStatusCode.OK), whole.Content);
            Assert.That(whole.Content, Is.EqualTo("hello world"));
            Assert.That(part.StatusCode, Is.EqualTo(HttpStatusCode.PartialContent), part.Content);
            Assert.That(part.Content, Is.EqualTo("hello"));
            Assert.That(issue.Attachments, Is.Empty, "not among the issue's own files");
        });
    }

    [Test, Category("AC2"), Category("AC22"), Category("TP-022")]
    public async Task Should_LeaveThemAsDrafts_When_ANoteNamesSomebodyElsesDraftOrAnotherProjects()
    {
        var key = (await VerdictCutAsync(1))[0];
        var others = await VerdictDraftAsync(World.Manager, "theirs.png", "image/png");
        var elsewhere = await VerdictDraftAsync(World.Member, "elsewhere.png", "image/png", World.OtherProject);
        var note = $"Receipt total is wrong {MediaText.Reference(others)} {MediaText.Reference(elsewhere)}";

        var row = await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed(note), Cancellation);
        var history = await VerdictHistoryAsync(key);
        var files = Api.IssueFiles(World.Member.Token);
        var theirs = await files.ContentRawAsync(key, others, null, Cancellation);
        var foreign = await files.ContentRawAsync(key, elsewhere, null, Cancellation);
        var theirsRow = await Attachments.AttachmentAsync(World.Company, others, Cancellation);
        var foreignRow = await Attachments.AttachmentAsync(World.Company, elsewhere, Cancellation);

        Assert.That(history, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(row.Verdict?.FileCount, Is.Zero);
            Assert.That(history[0].Attachments, Is.Empty);
            Assert.That(theirs.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), theirs.Content);
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), foreign.Content);
            Assert.That(theirsRow?.OwnerType, Is.EqualTo("DRAFT"));
            Assert.That(theirsRow?.OwnerId, Is.EqualTo(World.Manager.Id), "still its uploader's");
            Assert.That(foreignRow?.OwnerType, Is.EqualTo("DRAFT"));
            Assert.That(foreignRow?.OwnerId, Is.EqualTo(World.Member.Id));
        });
    }

    [Test, Category("AC2"), Category("AC18"), Category("TP-023")]
    public async Task Should_LetTheUploaderAndAManagerRemoveAFile_Until_TheReleaseIsClosed()
    {
        var colleague = await ColleagueAsync();
        var key = (await VerdictCutAsync(1))[0];
        var mine = await VerdictDraftAsync(World.Member, "mine.png", "image/png");
        var managers = await VerdictDraftAsync(World.Member, "managers.png", "image/png");
        var kept = await VerdictDraftAsync(World.Member, "kept.png", "image/png");
        var note = $"Receipt total is wrong {MediaText.Reference(mine)} {MediaText.Reference(managers)} {MediaText.Reference(kept)}";
        await MemberVerdicts.RecordAsync(Release, key, VerdictBodies.Failed(note), Cancellation);

        var byColleague = await Api.IssueFiles(colleague.Token).RemoveRawAsync(key, mine, Cancellation);
        var byUploader = await Api.IssueFiles(World.Member.Token).RemoveRawAsync(key, mine, Cancellation);
        var byManager = await Api.IssueFiles(World.Manager.Token).RemoveRawAsync(key, managers, Cancellation);
        await SqlAsync("UPDATE release SET status = 'CLOSED', closed_at = cut_at WHERE id = @release", ("release", Release));
        var afterClose = await Api.IssueFiles(World.Member.Token).RemoveRawAsync(key, kept, Cancellation);
        var served = await Api.IssueFiles(World.Member.Token).ContentRawAsync(key, kept, null, Cancellation);
        var gone = await Api.IssueFiles(World.Member.Token).ContentRawAsync(key, mine, null, Cancellation);
        var history = await VerdictHistoryAsync(key);

        Assert.That(history, Has.Count.EqualTo(1), "the verdict stays");
        Assert.Multiple(() =>
        {
            Assert.That(byColleague.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byColleague.Content);
            Assert.That(byUploader.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byUploader.Content);
            Assert.That(byManager.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), byManager.Content);
            AssertProblem(afterClose, HttpStatusCode.UnprocessableEntity, "release-frozen");
            Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
            Assert.That(gone.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), gone.Content);
            Assert.That(history[0].Note, Is.EqualTo(note), "and its note");
            Assert.That(history[0].Attachments.Select(file => file.Id), Is.EqualTo(new[] { kept }));
        });
    }

    [Test, Category("AC2"), Category("AC22"), Category("TP-024")]
    public async Task Should_Answer404ForAVerdictsFile_When_TheCallerHoldsNoGrantOrBelongsToAnotherCompany()
    {
        var key = (await VerdictCutAsync(1))[0];
        var file = await VerdictDraftAsync(World.Member, "shot.png", "image/png");
        await MemberVerdicts.RecordAsync(
            Release, key, VerdictBodies.Failed($"Receipt total is wrong {MediaText.Reference(file)}"), Cancellation);

        foreach (var name in new[] { "NoGrant", "Outsider" })
        {
            var files = Api.IssueFiles(Actor(name).Token);
            var content = await files.ContentRawAsync(key, file, null, Cancellation);
            var removal = await files.RemoveRawAsync(key, file, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {content.Content}");
                Assert.That(removal.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{name}: {removal.Content}");
            });
        }

        var served = await Api.IssueFiles(World.Member.Token).ContentRawAsync(key, file, null, Cancellation);
        Assert.That(served.StatusCode, Is.EqualTo(HttpStatusCode.OK), served.Content);
    }

    /// <summary>A second Member of the project, who uploaded nothing.</summary>
    private async Task<StackActor> ColleagueAsync()
    {
        var id = await Seed.TrackerMemberAsync(World.Company, "Cora Colleague", RoleIds.Member, [World.Project], Cancellation);
        return new StackActor(id, await IssuedSessionAsync(id, World.Company));
    }
}
