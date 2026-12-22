using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// What a failure shows outside the release page (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>): the board
/// card's mark (AC5), the issue's own verdicts (AC7) and the assistant's <c>failedVerdict</c> (AC7, AC21).
/// </summary>
public sealed class FailedMarkTests : ReadTest
{
    [Test, Category("AC5"), Category("TP-039")]
    public async Task Should_SayFailedInTheReleaseOnTheCard_When_TheFailureStandsAndTheIssueIsNotDone()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var tester = VerdictsOn(release);
        var failedIn = new FailedIn(release, "Backend", "2.4.0");

        await tester.FailAsync(shop[1], "Refund is doubled");
        var failed = await ReadMarksAsync(shop[1]);
        await LetAMinutePassAsync(shop[1]);
        await MoveAsync(shop[1], "In review");
        var inReview = await ReadMarksAsync(shop[1]);
        await MoveAsync(shop[1], "Done");
        var done = await ReadMarksAsync(shop[1]);
        await MoveAsync(shop[1], "Working");
        var workingAgain = await ReadMarksAsync(shop[1]);
        await tester.PassAsync(shop[1]);
        var passed = await ReadMarksAsync(shop[1]);
        await tester.FailAsync(shop[1], "Still doubled");
        var failedAgain = await ReadMarksAsync(shop[1]);
        await tester.ClearAsync(shop[1]);
        var clearedBackToDone = await ReadMarksAsync(shop[1]);

        await MoveAsync(shop[3], "Working");
        await tester.FailAsync(shop[3], "List is empty");
        var failedWhileWorking = await ReadMarksAsync(shop[3]);
        await tester.ClearAsync(shop[3]);
        var clearedStillWorking = await ReadMarksAsync(shop[3]);

        await RemoveTheMoveAsync("Done", "Working");
        var refused = await tester.FailAsync(shop[4], "Reset link is dead");
        var moveRefused = await ReadMarksAsync(shop[4]);

        Assert.Multiple(() =>
        {
            Assert.That(failed, Is.EqualTo(new[] { failedIn }), "failed, moved to Working");
            Assert.That(inReview, Is.EqualTo(new[] { failedIn }), "its fix is in review");
            Assert.That(done, Is.All.Null, "done again");
            Assert.That(workingAgain, Is.EqualTo(new[] { failedIn }), "moved back to Working, not passed since");
            Assert.That(passed, Is.All.Null, "passed");
            Assert.That(failedAgain, Is.EqualTo(new[] { failedIn }), "failed a second time");
            Assert.That(clearedBackToDone, Is.All.Null, "cleared, and back in Done");
            Assert.That(failedWhileWorking, Is.EqualTo(new[] { failedIn }), "STK-3 failed while Working");
            Assert.That(clearedStillWorking, Is.EqualTo(new FailedIn?[] { null }), "STK-3 cleared: still a card, with no mark");
            Assert.That(
                (refused.TestState, refused.Status.Name),
                Is.EqualTo((IssueTestState.FAILED, "Done")),
                "STK-4: the move to Working was refused");
            Assert.That(moveRefused, Is.All.Null, "STK-4 is still marked done");
        });
    }

    [Test, Category("AC7"), Category("AC4"), Category("TP-040")]
    public async Task Should_ListEveryVerdictNewestFirstWithNoteAndFiles_When_TheIssueWasTestedInTwoReleases()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var member = VerdictsOn(release);
        var file = await new UploadClient(Api, World.Member.Token).DraftAsync(
            World.Project, "log.txt", "text/plain", Encoding.UTF8.GetBytes("refund sent twice"), Cancellation);
        var note = $"Refund is doubled ![log.txt](attachment:{file.Id:D})";
        await member.FailAsync(shop[1], note);
        await LetAMinutePassAsync(shop[1]);
        await VerdictsOn(release, World.Manager).PassAsync(shop[1]);
        await LetAMinutePassAsync(shop[1]);
        await member.ClearAsync(shop[1]);
        await LetAMinutePassAsync(shop[1]);
        await member.NotTestedAsync(shop[1], "Env down");
        await LetAMinutePassAsync(shop[1]);
        await CloseBySqlAsync(release);
        await InAsync(shop[1], new StackIds(shop.Backend.Stack, shop.NextReleaseId));
        await CutAsync(shop.NextReleaseId);
        await VerdictsOn(shop.NextReleaseId).PassAsync(shop[1], "API_ONLY");

        var verdicts = (await MemberIssues.GetAsync(shop[1], Cancellation)).Verdicts;
        var asAssistant = (await Api.Issues(World.MemberAssistant.Token).GetAsync(shop[1], Cancellation)).Verdicts;
        var asCi = (await Api.Issues(World.Ci.Token).GetAsync(shop[1], Cancellation)).Verdicts;

        Assert.Multiple(() =>
        {
            Assert.That(
                verdicts.Select(verdict => (verdict.Result, verdict.Version, verdict.Checked, verdict.Note)),
                Is.EqualTo(new (TestVerdictResult, string, CheckedSurface?, string?)[]
                {
                    (TestVerdictResult.PASS, "2.5.0", CheckedSurface.API_ONLY, null),
                    (TestVerdictResult.NOT_TESTED, "2.4.0", null, "Env down"),
                    (TestVerdictResult.CLEARED, "2.4.0", null, null),
                    (TestVerdictResult.PASS, "2.4.0", CheckedSurface.SCREEN, null),
                    (TestVerdictResult.FAIL, "2.4.0", CheckedSurface.SCREEN, note),
                }),
                "newest first: result, release, what was checked and note");
            Assert.That(
                verdicts.Select(verdict => (verdict.ReleaseId, verdict.StackName)),
                Is.EqualTo(new[]
                {
                    (shop.NextReleaseId, "Backend"), (release, "Backend"), (release, "Backend"), (release, "Backend"),
                    (release, "Backend"),
                }),
                "the release of each");
            Assert.That(
                verdicts.Select(verdict => verdict.RecordedBy.Id),
                Is.EqualTo(new[] { World.Member.Id, World.Member.Id, World.Member.Id, World.Manager.Id, World.Member.Id }),
                "who recorded each");
            Assert.That(
                verdicts.Select(verdict => verdict.Attachments.Select(attachment => attachment.Id).ToArray()),
                Is.EqualTo(new Guid[][] { [], [], [], [], [file.Id] }),
                "only the failure carries the file");
            Assert.That(
                asAssistant.Select(verdict => verdict.Id),
                Is.EqualTo(verdicts.Select(verdict => verdict.Id)),
                "an assistant reads them");
            Assert.That(
                asCi.Select(verdict => verdict.Id), Is.EqualTo(verdicts.Select(verdict => verdict.Id)), "CI reads them");
        });
    }

    [Test, Category("AC7"), Category("AC21"), Category("TP-041")]
    public async Task Should_TellTheAssistantWhyItFailed_When_TheFailureStandsAndNotOtherwise()
    {
        var shop = await ReadShopAsync();
        var release = shop.Backend.Release;
        var tester = VerdictsOn(release);
        var file = await new UploadClient(Api, World.Member.Token).DraftAsync(
            World.Project, "log.txt", "text/plain", Encoding.UTF8.GetBytes("refund sent twice"), Cancellation);
        var note = $"Refund is doubled ![log.txt](attachment:{file.Id:D})";

        var untested = await ReadFailedVerdictAsync(shop[1]);
        await tester.FailAsync(shop[1], note);
        var failed = await ReadFailedVerdictAsync(shop[1]);
        await LetAMinutePassAsync(shop[1]);
        await MoveAsync(shop[1], "In review");
        var inReview = await ReadFailedVerdictAsync(shop[1]);
        await MoveAsync(shop[1], "Done");
        var done = await ReadFailedVerdictAsync(shop[1]);
        await tester.PassAsync(shop[1]);
        var passed = await ReadFailedVerdictAsync(shop[1]);
        await LetAMinutePassAsync(shop[1]);
        await MoveAsync(shop[1], "Working");
        await tester.FailAsync(shop[1], "Still doubled");
        var failedAgain = await ReadFailedVerdictAsync(shop[1]);
        await tester.ClearAsync(shop[1]);
        var cleared = await ReadFailedVerdictAsync(shop[1]);

        Assert.Multiple(() =>
        {
            Assert.That(untested, Is.Null, "nothing recorded");
            Assert.That(
                (failed?.Result, failed?.ReleaseId, failed?.Version, failed?.Note),
                Is.EqualTo(((TestVerdictResult?)TestVerdictResult.FAIL, (Guid?)release, "2.4.0", note)),
                "the failure, its release and why");
            Assert.That(failed?.Attachments.Select(attachment => attachment.Id), Is.EqualTo(new[] { file.Id }), "its file");
            Assert.That(inReview?.Note, Is.EqualTo(note), "its fix is in review");
            Assert.That(done, Is.Null, "done again");
            Assert.That(passed, Is.Null, "passed");
            Assert.That(failedAgain?.Note, Is.EqualTo("Still doubled"), "failed again while Working");
            Assert.That(cleared, Is.Null, "cleared, the issue still Working");
        });
    }
}
