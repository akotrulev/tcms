using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC13 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: an assistant's token reaches the same board, move and block
/// operations as its owner, under the owner's reach (TP-124–TP-128, TP-130). TP-100 and TP-128 share one arm, in
/// <see cref="CloseGuardBoardTests"/>. An assistant's <c>by</c> on a block is recorded as the owner's other writes are (OQ11).
/// </summary>
[TestFixture]
public sealed class AssistantBoardTests : BoardTest
{
    [Test, Category("AC13"), Category("TP-124"), Category("TC-BRD-070")]
    public async Task Should_GiveTheSameResultAsItsOwner_When_AnAssistantMovesACardByColumn()
    {
        var assistant = await MemberAssistantAsync();
        var viaAssistant = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Assistant's move");
        var viaOwner = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Owner's move");
        var assistantMoves = await Stage.MovesAsync(World.Yard, assistant.Token);
        var ownerMoves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var byAssistant = await assistantMoves.ByBoardAsync(viaAssistant, IssueStatusRole.WORKING);
        var byOwner = await ownerMoves.ByBoardAsync(viaOwner, IssueStatusRole.WORKING);

        var assistantMarks = await BoardRows.MarksAsync(World.Company, viaAssistant, Cancellation);
        var ownerMarks = await BoardRows.MarksAsync(World.Company, viaOwner, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(byAssistant.StatusCode, Is.EqualTo(HttpStatusCode.OK), byAssistant.Content);
            Assert.That(byOwner.StatusCode, Is.EqualTo(HttpStatusCode.OK), byOwner.Content);
            Assert.That(assistantMarks.StatusId, Is.EqualTo(ownerMarks.StatusId), "the same status");
            Assert.That(assistantMarks.StatusRole, Is.EqualTo(IssueStatusRole.WORKING), $"{viaAssistant} status {assistantMarks.StatusName}");
        });
    }

    [Test, Category("AC13"), Category("AC8"), Category("TP-125"), Category("TC-BRD-071")]
    public async Task Should_IncludeInTheNamedStacksRelease_When_AnAssistantDropsAnUnstackedIssueWithAStackId()
    {
        var assistant = await MemberAssistantAsync();
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Assistant picks Frontend");
        var moves = await Stage.MovesAsync(World.Yard, assistant.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, World.Yard.Frontend.Id);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StackId, Is.EqualTo(World.Yard.Frontend.Id), "stack");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Frontend.OpenRelease), "release");
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC13"), Category("AC8"), Category("TP-126"), Category("TC-BRD-071")]
    public async Task Should_BeDoneWithoutAReleaseAndGuessNothing_When_AnAssistantDropsAnUnstackedIssueWithNoStackId()
    {
        var assistant = await MemberAssistantAsync();
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Assistant guesses nothing");
        var moves = await Stage.MovesAsync(World.Yard, assistant.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.Null, "stack");
            Assert.That(marks.ReleaseId, Is.Null, "release");
        });
    }

    [Test, Category("AC13"), Category("AC12"), Category("TP-127"), Category("TC-BRD-072")]
    public async Task Should_BlockThenUnblockAndRecordBoth_When_AnAssistantBlocksWithAReason()
    {
        var assistant = await MemberAssistantAsync();
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Assistant blocks");
        var issueId = await Stage.IssueIdAsync(key);
        var issues = Api.Issues(assistant.Token);

        var blocked = await issues.BlockRawAsync(key, "Waiting on the key", Cancellation);
        var unblocked = await issues.UnblockRawAsync(key, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var blocks = await BoardRows.ChangesOfAsync(World.Company, "issue.blocked", issueId, Cancellation);
        var unblocks = await BoardRows.ChangesOfAsync(World.Company, "issue.unblocked", issueId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(blocked.StatusCode, Is.EqualTo(HttpStatusCode.OK), blocked.Content);
            Assert.That(ApiClient.Deserialize<Issue>(blocked).Blocked?.By?.Id, Is.EqualTo(World.Member.Id), "by, as for the owner's other writes");
            Assert.That(unblocked.StatusCode, Is.EqualTo(HttpStatusCode.OK), unblocked.Content);
            Assert.That(marks.BlockedAt, Is.Null, "the mark is cleared");
            Assert.That(blocks, Has.Count.EqualTo(1), "issue.blocked rows");
            Assert.That(unblocks, Has.Count.EqualTo(1), "issue.unblocked rows");
        });
    }

    [Test, Category("AC13"), Category("AC11"), Category("TP-128"), Category("TC-BRD-050")]
    public async Task Should_BeBoundByReviewToCloseLikeItsOwner_When_AnAssistantMovesTheOwnersIssueIntoInRelease()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var assistant = await MemberAssistantAsync();
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.IN_REVIEW, "Owner's own", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var moves = await Stage.MovesAsync(World.Yard, assistant.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.IN_REVIEW), $"{key} status {marks.StatusName}");
            Assert.That(marks.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC13"), Category("TP-130"), Category("TC-BRD-073")]
    public async Task Should_Answer404OnAMove_When_TheAssistantsOwnerHasNoGrantOnTheProject()
    {
        var assistant = await NoGrantAssistantAsync();
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Out of reach");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await Api.Boards(assistant.Token).MoveRawAsync(
            moves.Board.Id, key, moves.Board.Column(IssueStatusRole.WORKING), null, Cancellation);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
        });
    }

    [Test, Category("AC13"), Category("TP-130"), Category("TC-BRD-073")]
    public async Task Should_Answer404OnABlock_When_TheAssistantsOwnerHasNoGrantOnTheProject()
    {
        var assistant = await NoGrantAssistantAsync();
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Out of reach");

        var response = await Api.Issues(assistant.Token).BlockRawAsync(key, "Not mine", Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
        });
    }
}
