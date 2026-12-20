using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC6, AC8, AC9 (a cut or closed release stays), AC10 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: the release effect of
/// every status change, by a board move, a transition, include and exclude (TP-072–TP-091, TP-093, TP-115). No move here names a
/// <c>stackId</c> or reads a card the board lists, so B3's gate runs it before B4. Red until B3: moves leave the release alone today. A cut or closed
/// release is seeded past the API (F8 makes the real ones); the stamp it holds is <see cref="BoardStage.FrozenStamp"/>.
/// </summary>
[TestFixture]
public sealed class ReleaseMoveTests : BoardTest
{
    [Test, Category("AC6"), Category("TP-072"), Category("TC-BRD-030")]
    public async Task Should_IncludeTheIssueInItsStacksOpenRelease_When_AStackedIssueIsMovedIntoInReleaseByTheBoard()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Fix Backend login", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var read = await MemberIssues.GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.EqualTo(World.Yard.Backend.Id));
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
            Assert.That(read.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
        });
    }

    [Test, Category("AC6"), Category("TP-073"), Category("TC-BRD-034")]
    public async Task Should_GiveTheSameIssue_When_TheTransitionToTheDoneRoleStatusIsUsed()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Fix Backend login", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByTransitionAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var read = await MemberIssues.GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.EqualTo(World.Yard.Backend.Id));
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
            Assert.That(read.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
        });
    }

    [TestCase(Placement.Tagged)]
    [TestCase(Placement.Targeting)]
    [Category("AC6"), Category("TP-074"), Category("TC-BRD-030")]
    public async Task Should_TargetThenIncludeInOneMove_When_TheIssueHasAStackOrAlreadyTargetsItsRelease(Placement placement)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Targeting or not", World.Yard.Backend, placement);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease), $"{placement}");
            Assert.That(marks.IncludedAt, Is.Not.Null, $"{placement}");
        });
    }

    [TestCase(IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.TO_DO)]
    [Category("AC6"), Category("TP-075"), Category("TC-BRD-032")]
    public async Task Should_ClearTheStampKeepTheTargetAndLandInTheColumnChosen_When_ACardLeavesInRelease(IssueStatusRole to)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Leaving the release", World.Yard.Backend, Placement.Included);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, to);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var read = await MemberIssues.GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<CardMoveResult>(response).Card.ColumnId, Is.EqualTo(moves.Board.Column(to)), "column");
            Assert.That(marks.StatusRole, Is.EqualTo(to), $"{key} status {marks.StatusName}");
            Assert.That(marks.IncludedAt, Is.Null, "release_included_at");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease), "the target is kept");
            Assert.That(read.ReleaseState, Is.EqualTo(IssueReleaseState.TARGETING));
        });
    }

    [Test, Category("AC9"), Category("TP-076"), Category("TC-BRD-030"), Category("TC-BRD-032")]
    public async Task Should_StayInTheCutRelease_When_ItsIssueIsMovedOutOfDone()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.DONE, "Shipped in the cut", closed: false);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.WORKING);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var read = await MemberIssues.GetAsync(key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.WORKING), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(cold.CutRelease), "still in the cut release");
            Assert.That(marks.IncludedAt, Is.EqualTo(BoardStage.FrozenStamp), "the stamp is not cleared");
            Assert.That(read.ReleaseState, Is.EqualTo(IssueReleaseState.IN));
        });
    }

    [Test, Category("AC9"), Category("TP-077"), Category("TC-BRD-032")]
    public async Task Should_StayInTheClosedRelease_When_ItsIssueIsMovedOutOfDone()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.DONE, "Shipped in the closed", closed: true);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.WORKING);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.WORKING), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(cold.ClosedRelease), "still in the closed release");
            Assert.That(marks.IncludedAt, Is.EqualTo(BoardStage.FrozenStamp), "the stamp is not cleared");
        });
    }

    [Test, Category("AC9"), Category("AC6"), Category("TP-077"), Category("TC-BRD-030")]
    public async Task Should_ChangeNothingAndAnswer200_When_AnIssueOfAClosedReleaseIsMovedBackIntoDone()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.WORKING, "Back into the closed", closed: true);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(cold.ClosedRelease));
            Assert.That(marks.IncludedAt, Is.EqualTo(BoardStage.FrozenStamp), "the stamp is unchanged");
        });
    }

    [TestCase(Via.Board)]
    [TestCase(Via.Transition)]
    [Category("AC8"), Category("TP-078"), Category("TC-BRD-031")]
    public async Task Should_SetTheOnlyActiveStackAndInclude_When_AnIssueWithNoStackIsDone(Via via)
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var key = await Stage.CardAsync(solo, IssueStatusRole.TO_DO, "Untagged in a one-product team");
        var moves = await Stage.MovesAsync(solo, World.Member.Token);

        var response = await moves.IntoInReleaseAsync(key, via);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.EqualTo(solo.Main.Id), "the project's only stack");
            Assert.That(marks.ReleaseId, Is.EqualTo(solo.Main.OpenRelease));
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC8"), Category("TP-079"), Category("TC-BRD-031")]
    public async Task Should_BeDoneWithoutARelease_When_TheProjectHasNoActiveStack()
    {
        var bare = await Stage.ProjectAsync("BRE", ProjectShape.Bare);
        var key = await Stage.CardAsync(bare, IssueStatusRole.TO_DO, "Nowhere to ship");
        var moves = await Stage.MovesAsync(bare, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.Null);
            Assert.That(marks.ReleaseId, Is.Null);
        });
    }

    [Test, Category("AC8"), Category("TP-080"), Category("TC-BRD-031"), Category("TC-BRD-042")]
    public async Task Should_BeDoneWithoutARelease_When_SeveralStacksAreActiveAndNoneIsNamed()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Which stack?");
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.Null);
            Assert.That(marks.ReleaseId, Is.Null);
        });
    }

    [Test, Category("AC8"), Category("TP-081"), Category("TC-BRD-031")]
    public async Task Should_GiveAnEpicNoStackAndRefuseNothing_When_ItIsMovedToDoneInAOneStackProject()
    {
        var solo = await Stage.ProjectAsync("SLO", ProjectShape.Solo);
        var key = await Stage.CardAsync(solo, IssueStatusRole.WORKING, "Checkout", typeName: "Epic");
        var moves = await Stage.MovesAsync(solo, World.Member.Token);

        var response = await moves.ByTransitionAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.StackId, Is.Null);
            Assert.That(marks.ReleaseId, Is.Null);
        });
    }

    [Test, Category("AC6"), Category("TP-082"), Category("TC-BRD-030")]
    public async Task Should_NotIncludeAndNotFail_When_TheIssuesStackHasBeenArchived()
    {
        var legacy = await Stage.StackRowAsync(World.Yard, "Legacy", archived: true);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Tagged before the archive");
        await Seed.PlaceIssueRowAsync(World.Company, key, legacy, null, null, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByTransitionAsync(key, IssueStatusRole.DONE);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.IncludedAt, Is.Null, "an archived stack ships nothing");
        });
    }

    [Test, Category("AC6"), Category("TP-083"), Category("TC-BRD-033")]
    public async Task Should_ShipNothing_When_AnIssueMovesToADoneKindStatusThatHoldsNoRole()
    {
        var wontDo = await Stage.AddWontDoAsync(World.Yard);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Not doing this", World.Yard.Backend, Placement.Tagged);

        var response = await MemberIssues.TransitionRawAsync(key, wontDo, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusId, Is.EqualTo(wontDo));
            Assert.That(marks.ReleaseId, Is.Null, "no release is targeted");
            Assert.That(marks.IncludedAt, Is.Null);
        });
    }

    [Test, Category("AC6"), Category("TP-083"), Category("TC-BRD-033")]
    public async Task Should_ClearTheStampAndKeepTheTarget_When_AnIncludedIssueMovesToADoneKindStatusThatHoldsNoRole()
    {
        var wontDo = await Stage.AddWontDoAsync(World.Yard);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Shipped then dropped", World.Yard.Backend, Placement.Included);

        var response = await MemberIssues.TransitionRawAsync(key, wontDo, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusId, Is.EqualTo(wontDo));
            Assert.That(marks.IncludedAt, Is.Null, "the stamp is cleared");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease), "the target is kept");
        });
    }

    [Test, Category("AC10"), Category("TP-084"), Category("TC-BRD-034"), Category("TC-BRD-047")]
    public async Task Should_MoveTheIssueToDoneAndInclude_When_IncludeIsCalledOnWork()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Add to release", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(marks.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC10"), Category("TP-085"), Category("TC-BRD-047")]
    public async Task Should_LeaveTheStatusAndStampTheRelease_When_IncludeIsCalledOnDoneWorkWithNoRelease()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Done without a release", World.Yard.Backend, Placement.Tagged);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "the status is left alone");
            Assert.That(after.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(after.IncludedAt, Is.Not.Null, "release_included_at");
        });
    }

    [Test, Category("AC10"), Category("TP-086"), Category("TC-BRD-048")]
    public async Task Should_Answer409AndChangeNothing_When_TheWorkflowForbidsTheMoveIncludeNeeds()
    {
        await Stage.RemoveMoveAsync(World.Yard, IssueStatusRole.WORKING, IssueStatusRole.DONE);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Cannot go straight to done", World.Yard.Backend, Placement.Tagged);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.ReleaseId, Is.Null, "release");
            Assert.That(after.IncludedAt, Is.Null, "release_included_at");
        });
    }

    [Test, Category("AC10"), Category("TP-087"), Category("TC-BRD-048")]
    public async Task Should_Refuse422ReleaseNeedsStack_When_AnIssueWithNoStackIsIncluded()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "No stack to include in");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-needs-stack"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
        });
    }

    [Test, Category("AC10"), Category("TP-087"), Category("TC-BRD-048")]
    public async Task Should_Refuse422EpicHasNoStack_When_AnEpicIsIncluded()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "An epic", typeName: "Epic");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("epic-has-no-stack"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
        });
    }

    [Test, Category("AC10"), Category("AC9"), Category("TP-087"), Category("TC-BRD-048")]
    public async Task Should_Refuse422ReleaseFrozen_When_TheIssueIsInACutRelease()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.WORKING, "In a cut release", closed: false);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var response = await moves.ByIncludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.IncludedAt, Is.EqualTo(before.IncludedAt), "release_included_at");
        });
    }

    [Test, Category("AC10"), Category("TP-088"), Category("TC-BRD-049")]
    public async Task Should_MoveToWorkingClearTheStampAndKeepTheTarget_When_ExcludeIsCalledOnDoneWork()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Take it out", World.Yard.Backend, Placement.Included);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByExcludeAsync(key);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.WORKING), $"{key} status {marks.StatusName}");
            Assert.That(marks.IncludedAt, Is.Null, "release_included_at");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease), "the target is kept");
        });
    }

    [Test, Category("AC10"), Category("TP-089"), Category("TC-BRD-049")]
    public async Task Should_LeaveTheStatus_When_ExcludeIsCalledOnAnIssueThatOnlyTargets()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Only targeting", World.Yard.Backend, Placement.Targeting);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByExcludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "the status is left alone");
            Assert.That(after.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
        });
    }

    [Test, Category("AC9"), Category("AC10"), Category("TP-090"), Category("TC-BRD-049")]
    public async Task Should_Refuse422ReleaseFrozenAndChangeNothing_When_ExcludeIsCalledOnAnIssueOfACutRelease()
    {
        var cold = await Stage.ProjectAsync("CLD", ProjectShape.Cold);
        var key = await Stage.FrozenCardAsync(cold, IssueStatusRole.DONE, "In a cut release", closed: false);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var moves = await Stage.MovesAsync(cold, World.Member.Token);

        var response = await moves.ByExcludeAsync(key);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("release-frozen"));
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "status");
            Assert.That(after.IncludedAt, Is.EqualTo(before.IncludedAt), "release_included_at");
        });
    }

    [Test, Category("AC6"), Category("AC10"), Category("TP-091"), Category("TC-BRD-083")]
    public async Task Should_CarryTheMoveInAndOutInTheFactAndTheHistory_When_TheOutboxHasDelivered()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Facts follow", World.Yard.Backend, Placement.Tagged);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);
        var workflow = await Stage.WorkflowAsync(World.Yard);
        var doneName = workflow.Statuses.Single(status => status.Id == moves.Board.Status(IssueStatusRole.DONE)).Name;
        var workingName = workflow.Statuses.Single(status => status.Id == moves.Board.Status(IssueStatusRole.WORKING)).Name;
        var issueId = await Stage.IssueIdAsync(key);

        var moveIn = await moves.ByBoardAsync(key, IssueStatusRole.DONE);
        await new ReaderFactsFlow(Suite.App).DeliverAsync(World.Company, Cancellation);
        var factIn = await TrackerRows.FactAsync(World.Company, key, Cancellation);
        var moveOut = await moves.ByBoardAsync(key, IssueStatusRole.WORKING);
        await new ReaderFactsFlow(Suite.App).DeliverAsync(World.Company, Cancellation);
        var factOut = await TrackerRows.FactAsync(World.Company, key, Cancellation);

        var actions = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(moveIn.StatusCode, Is.EqualTo(HttpStatusCode.OK), moveIn.Content);
            Assert.That(moveOut.StatusCode, Is.EqualTo(HttpStatusCode.OK), moveOut.Content);
            Assert.That(factIn.StatusName, Is.EqualTo(doneName), "fact status after the move in");
            Assert.That(factIn.StackId, Is.EqualTo(World.Yard.Backend.Id), "fact stack");
            Assert.That(factIn.ReleaseIncludedAt, Is.Not.Null, "fact release_included_at after the move in");
            Assert.That(factOut.StatusName, Is.EqualTo(workingName), "fact status after the move out");
            Assert.That(factOut.ReleaseIncludedAt, Is.Null, "fact release_included_at after the move out");
            Assert.That(actions.Count(action => action == "issue.moved"), Is.EqualTo(2), $"history: {string.Join(", ", actions)}");
        });
    }

    [Test, Category("AC6"), Category("TP-093"), Category("TC-BRD-035")]
    public async Task Should_BeIncludedAgainOnce_When_ACardLeavesInReleaseAndComesBack()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Out and in again", World.Yard.Backend, Placement.Included);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var out1 = await moves.ByBoardAsync(key, IssueStatusRole.WORKING);
        var whileOut = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var in2 = await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var again = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var inRelease = await BoardRows.IncludedInAsync(World.Company, World.Yard.Backend.OpenRelease, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(out1.StatusCode, Is.EqualTo(HttpStatusCode.OK), out1.Content);
            Assert.That(in2.StatusCode, Is.EqualTo(HttpStatusCode.OK), in2.Content);
            Assert.That(whileOut.IncludedAt, Is.Null, "out of the release while in Working");
            Assert.That(again.IncludedAt, Is.Not.Null, "included again");
            Assert.That(inRelease, Is.EqualTo(1), "one membership of Backend 1.1.0");
        });
    }

    [Test, Category("AC6"), Category("TP-115"), Category("TC-BRD-086")]
    public async Task Should_IncludeOnceAndAnswerNo500_When_TwoPeopleMoveOneStackedCardIntoInReleaseAtOnce()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.TO_DO, "Two hands", World.Yard.Backend, Placement.Tagged);
        var milo = await Stage.MovesAsync(World.Yard, World.Member.Token);
        var nora = await Stage.MovesAsync(World.Yard, World.Peer.Token);

        var responses = await Task.WhenAll(milo.ByBoardAsync(key, IssueStatusRole.DONE), nora.ByBoardAsync(key, IssueStatusRole.DONE));

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var inRelease = await BoardRows.IncludedInAsync(World.Company, World.Yard.Backend.OpenRelease, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(responses.Select(response => response.StatusCode), Is.EqualTo(new[] { HttpStatusCode.OK, HttpStatusCode.OK }), "last write wins");
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.ReleaseId, Is.EqualTo(World.Yard.Backend.OpenRelease));
            Assert.That(inRelease, Is.EqualTo(1), "one membership");
        });
    }
}
