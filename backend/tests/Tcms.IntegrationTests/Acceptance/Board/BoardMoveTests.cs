using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC5 and AC7 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: the board's move by column, with and without
/// <c>stackId</c> (TP-052–TP-055, TP-059–TP-065, TP-155). Every arm that names a <c>stackId</c> or reads a card is here, so B4's
/// gate runs it. The body field is <c>toColumnId</c> (OQ19). Not here: TP-056–TP-058, TP-096, TP-102, TP-103 (the existing
/// <c>BoardMoveServiceTests</c> and <c>CloseGuard</c> tests).
/// </summary>
[TestFixture]
public sealed class BoardMoveTests : BoardTest
{
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.TO_DO)]
    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.DONE)]
    [Category("AC5"), Category("TP-052"), Category("TC-BRD-020")]
    public async Task Should_TakeTheColumnsDefaultStatusByRole_When_AMemberMovesACardToAColumn(IssueStatusRole from, IssueStatusRole to)
    {
        var key = await Stage.CardAsync(World.Yard, from, "A card to move", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var result = await MemberBoards.MoveAsync(moves.Board.Id, key, moves.Board.Column(to), null, HttpStatusCode.OK, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(result.Card.ColumnId, Is.EqualTo(moves.Board.Column(to)), $"{from} to {to}: card column");
            Assert.That(result.Card.Status.Id, Is.EqualTo(moves.Board.Status(to)), $"{from} to {to}: card status");
            Assert.That(marks.StatusId, Is.EqualTo(moves.Board.Status(to)), $"{from} to {to}: stored status");
        });
    }

    [TestCase(IssueStatusRole.IN_REVIEW, IssueStatusRole.TO_DO)]
    [TestCase(IssueStatusRole.DONE, IssueStatusRole.TO_DO)]
    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.DONE)]
    [Category("AC5"), Category("TP-053"), Category("TC-BRD-021")]
    public async Task Should_AllowTheMove_When_NoWorkflowEditHasRemovedIt(IssueStatusRole from, IssueStatusRole to)
    {
        var placement = from == IssueStatusRole.DONE ? Placement.Included : Placement.Tagged;
        var key = await Stage.CardAsync(World.Yard, from, "Any move goes", World.Yard.Backend, placement);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, to);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"{from} to {to}: {response.Content}");
            Assert.That(marks.StatusId, Is.EqualTo(moves.Board.Status(to)), $"{from} to {to}: stored status");
        });
    }

    [Test, Category("AC4"), Category("AC5"), Category("TP-054"), Category("TC-BRD-022")]
    public async Task Should_MoveAStoryNewToRefiningToReadyAndThenListItInToDo_When_RefinementIsWalked()
    {
        var story = await Stage.CreateAsync(World.Yard, "Story", "A story to refine");
        var refinement = await Stage.RefinementAsync(World.Yard);
        var columns = refinement.Columns.OrderBy(column => column.Position).ToList();
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var atNew = await BoardRows.MarksAsync(World.Company, story, Cancellation);
        var toRefining = await MemberBoards.MoveAsync(refinement.Id, story, columns[1].Id, null, HttpStatusCode.OK, Cancellation);
        var toReady = await MemberBoards.MoveAsync(refinement.Id, story, columns[2].Id, null, HttpStatusCode.OK, Cancellation);

        var atReady = await BoardRows.MarksAsync(World.Company, story, Cancellation);
        var building = await moves.CardAsync(story);
        Assert.Multiple(() =>
        {
            Assert.That(atNew.StatusId, Is.EqualTo(columns[0].DefaultStatusId), "the story starts in New");
            Assert.That(toRefining.Card.ColumnId, Is.EqualTo(columns[1].Id), "in Refining");
            Assert.That(toReady.Card.ColumnId, Is.EqualTo(columns[2].Id), "in Ready");
            Assert.That(atReady.StatusRole, Is.EqualTo(IssueStatusRole.TO_DO), "Ready's status is To do");
            Assert.That(building.ColumnId, Is.EqualTo(moves.Board.Column(IssueStatusRole.TO_DO)), "listed in To do on Board");
        });
    }

    [Test, Category("AC5"), Category("TP-055"), Category("TC-BRD-023")]
    public async Task Should_Answer409NamingTheLegalTargetsAndChangeNothing_When_TheManagersWorkflowHasRemovedTheMove()
    {
        await Stage.RemoveMoveAsync(World.Yard, IssueStatusRole.WORKING, IssueStatusRole.IN_REVIEW);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Cannot go to review", World.Yard.Backend, Placement.Tagged);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.IN_REVIEW);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("To do"), "a legal target");
            Assert.That(response.Content, Does.Contain("Done"), "a legal target");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.ReleaseId, Is.EqualTo(before.ReleaseId), "release");
        });
    }

    [Test, Category("AC7"), Category("AC8"), Category("TP-059"), Category("TC-BRD-004")]
    public async Task Should_TakeTheNamedStackAndIncludeInItsRelease_When_AnUnstackedIssueIsDroppedOnInReleaseWithAStackId()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Which stack?");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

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

    [Test, Category("AC7"), Category("TP-060"), Category("TC-BRD-042")]
    public async Task Should_Refuse422ReleaseWrongStackAndChangeNothing_When_AStackedIssueIsDroppedWithAnotherStackId()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Backend's card", World.Yard.Backend, Placement.Tagged);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, World.Yard.Frontend.Id);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-wrong-stack"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.StackId, Is.EqualTo(World.Yard.Backend.Id), "stack");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC7"), Category("TP-060"), Category("TC-BRD-042")]
    public async Task Should_Answer200_When_AStackedIssueIsDroppedWithItsOwnStackId()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Backend's card", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, World.Yard.Backend.Id);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease), "release");
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC7"), Category("AC8"), Category("TP-061"), Category("TC-BRD-042")]
    public async Task Should_Refuse422StackArchivedAndChangeNothing_When_TheStackIdIsOfAnArchivedStack()
    {
        await Api.Stacks(World.Manager.Token).ArchiveAsync(World.Yard.Frontend.Id, HttpStatusCode.OK, Cancellation);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Into an archived stack");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, World.Yard.Frontend.Id);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("stack-archived"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.StackId, Is.Null, "stack");
            Assert.That(after.ReleaseId, Is.Null, "release");
        });
    }

    [Test, Category("AC7"), Category("TP-062"), Category("TC-BRD-042")]
    public async Task Should_Refuse400NamingStackIdAndChangeNothing_When_TheStackIdIsUnknown()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Unknown stack");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, Ids.NewId());

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "stackId"), Is.Not.Empty);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.StackId, Is.Null, "stack");
        });
    }

    [Test, Category("AC7"), Category("TP-062"), Category("TC-BRD-042")]
    public async Task Should_Refuse400NamingStackIdAndChangeNothing_When_TheStackIdIsAnotherProjectsStack()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Another project's stack");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, solo.Main.Id);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "stackId"), Is.Not.Empty);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.StackId, Is.Null, "stack");
        });
    }

    [Test, Category("AC7"), Category("TP-062"), Category("TC-BRD-042")]
    public async Task Should_Refuse400NamingStackIdAndDiscloseNothing_When_TheStackIdIsAnotherCompanysStack()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Another company's stack");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE, World.UmbraStack);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "stackId"), Is.Not.Empty);
            Assert.That(response.Content, Does.Not.Contain("Umbra"), "no data of the other company");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.StackId, Is.Null, "stack");
        });
    }

    [Test, Category("AC7"), Category("TP-063"), Category("TC-BRD-042")]
    public async Task Should_MoveTheStatusAndLeaveTheStackUnset_When_TheStackIdComesWithAColumnThatIsNotInRelease()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Stack id on Working");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.WORKING, World.Yard.Frontend.Id);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusId, Is.EqualTo(moves.Board.Status(IssueStatusRole.WORKING)), "status");
            Assert.That(marks.StackId, Is.Null, "stack");
        });
    }

    [Test, Category("AC7"), Category("TP-064"), Category("TC-BRD-042")]
    public async Task Should_LandInItsOwnStacksGroup_When_AStackedCardIsDroppedOnInReleaseWithNoStackId()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Frontend's card", World.Yard.Frontend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var result = await MemberBoards.MoveAsync(moves.Board.Id, key, moves.Board.Column(IssueStatusRole.DONE), null, HttpStatusCode.OK, Cancellation);

        var card = await moves.CardAsync(key);
        Assert.Multiple(() =>
        {
            Assert.That(result.Card.Stack?.Name, Is.EqualTo("Frontend"), "the move's card");
            Assert.That(card.Stack?.Name, Is.EqualTo("Frontend"), "the card read afterwards");
            Assert.That(card.ReleaseVersion, Is.EqualTo("2.0.0"), "release");
            Assert.That(card.ReleaseState, Is.EqualTo(IssueReleaseState.IN), "state");
        });
    }

    [Test, Category("AC5"), Category("TP-065"), Category("TC-BRD-080")]
    public async Task Should_Answer401_When_TheMoveCarriesNoToken()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Anonymous move");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await Api.Boards(string.Empty).MoveRawAsync(moves.Board.Id, key, moves.Board.Column(IssueStatusRole.WORKING), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }

    [TestCase("NoGrant")]
    [TestCase("Outsider")]
    [Category("AC5"), Category("TP-065"), Category("TC-BRD-080")]
    public async Task Should_Answer404AndChangeNothing_When_TheCallerCannotSeeTheProject(string actor)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Not yours to move");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await Api.Boards(Actor(actor).Token).MoveRawAsync(
            moves.Board.Id, key, moves.Board.Column(IssueStatusRole.WORKING), null, Cancellation);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{actor}: {response.Content}");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
        });
    }

    [Test, Category("AC5"), Category("TP-065"), Category("TC-BRD-080")]
    public async Task Should_Answer404AndChangeNothing_When_TheKeyIsAnotherCompanys()
    {
        var before = await BoardRows.MarksAsync(World.UmbraCompany, World.UmbraIssue, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(World.UmbraIssue, IssueStatusRole.WORKING);

        var after = await BoardRows.MarksAsync(World.UmbraCompany, World.UmbraIssue, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
        });
    }

    [Test, Category("AC5"), Category("AC12"), Category("TP-155"), Category("TC-BRD-080")]
    public async Task Should_Answer404OnEveryOperationAndChangeNothing_When_TheKeyIsAnotherCompanys()
    {
        var before = await BoardRows.MarksAsync(World.UmbraCompany, World.UmbraIssue, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var move = await moves.ByBoardAsync(World.UmbraIssue, IssueStatusRole.DONE);
        var block = await MemberIssues.BlockRawAsync(World.UmbraIssue, "Not yours", Cancellation);
        var unblock = await MemberIssues.UnblockRawAsync(World.UmbraIssue, Cancellation);
        var include = await moves.ByIncludeAsync(World.UmbraIssue);
        var exclude = await moves.ByExcludeAsync(World.UmbraIssue);

        var after = await BoardRows.MarksAsync(World.UmbraCompany, World.UmbraIssue, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(move.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"move: {move.Content}");
            Assert.That(block.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"block: {block.Content}");
            Assert.That(unblock.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"unblock: {unblock.Content}");
            Assert.That(include.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"include: {include.Content}");
            Assert.That(exclude.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"exclude: {exclude.Content}");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.BlockedAt, Is.Null, "no mark");
            Assert.That(after.IncludedAt, Is.EqualTo(before.IncludedAt), "release_included_at");
        });
    }
}
