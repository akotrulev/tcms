using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC11 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: with review-to-close on, the assignee cannot move their own issue
/// into In release by any path — a board move, a transition, include, or through an assistant (TP-097–TP-101, TP-105). A later feature
/// that adds a path moving a status adds a row here. Red until B3: the guard binds only the old <c>Done</c> transition today.
/// </summary>
[TestFixture]
public sealed class CloseGuardBoardTests : BoardTest
{
    [Test, Category("AC11"), Category("TP-097"), Category("TC-BRD-050")]
    public async Task Should_Answer409AndChangeNothing_When_TheAssigneeMovesTheirIssueIntoInReleaseByTheBoard()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.TO_DO, "Mine to close", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("a second person"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.ReleaseId, Is.Null, "release");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC11"), Category("TP-098"), Category("TC-BRD-050")]
    public async Task Should_Answer409AndChangeNothing_When_TheAssigneeTransitionsTheirIssueToTheDoneRoleStatus()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.IN_REVIEW, "Mine to close", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByTransitionAsync(key, IssueStatusRole.DONE);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("a second person"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC11"), Category("TP-099"), Category("TC-BRD-050")]
    public async Task Should_Answer409AndChangeNothing_When_TheAssigneeIncludesTheirIssue()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.WORKING, "Mine to include", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(response.Content, Does.Contain("a second person"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.ReleaseId, Is.Null, "release");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC11"), Category("AC13"), Category("TP-100"), Category("TC-BRD-050")]
    public async Task Should_RefuseTheAssigneesAssistantAsItsOwnerIsRefused_When_TheBoardMoveGoesIntoInRelease()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var assistant = await MemberAssistantAsync();
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.TO_DO, "Mine to close", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, assistant.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC11"), Category("TP-101"), Category("TC-BRD-051")]
    public async Task Should_IncludeTheIssue_When_ASecondPersonMovesItIntoInRelease()
    {
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.TO_DO, "Milo's, closed by Nora", World.Yard.Backend, Placement.Tagged, World.Member.Id);
        var moves = await Stage.MovesAsync(World.Yard, World.Peer.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC11"), Category("TP-105"), Category("TC-BRD-052")]
    public async Task Should_Answer409AndChangeNothing_When_TheAssigneeMovesToADoneKindStatusThatHoldsNoRole()
    {
        var wontDo = await Stage.AddWontDoAsync(World.Yard);
        await Stage.ReviewToCloseAsync(World.Yard, true);
        var key = await Stage.CardAsync(
            World.Yard, IssueStatusRole.WORKING, "Mine to drop", World.Yard.Backend, Placement.Tagged, World.Member.Id);

        var response = await MemberIssues.TransitionRawAsync(key, wontDo, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.WORKING), $"{key} status {marks.StatusName}");
        });
    }
}
