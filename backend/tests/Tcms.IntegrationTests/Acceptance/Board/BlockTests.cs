using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Board;

/// <summary>
/// AC12 of <c>docs/specs/2026-12-20-three-column-board-design.md</c>: Blocked is a mark on the card, with a reason, not a status
/// (TP-106–TP-120). The card's own <c>blocked</c> field and the board's filter are in <see cref="BoardListingTests"/>. Red until B3: block
/// and unblock answer <c>501</c> and entering Done leaves a mark alone.
/// </summary>
[TestFixture]
public sealed class BlockTests : BoardTest
{
    private const string Reason = "Waiting on the Backend release key";

    [Test, Category("AC12"), Category("TP-106"), Category("TC-BRD-054")]
    public async Task Should_MarkTheIssueAndLeaveItsStatus_When_AMemberBlocksItWithAReason()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Needs the key");
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);

        var response = await MemberIssues.BlockRawAsync(key, Reason, Cancellation);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var blocked = ApiClient.Deserialize<Issue>(response).Blocked;
            Assert.That(blocked?.Reason, Is.EqualTo(Reason), "blocked.reason");
            Assert.That(blocked?.By?.Id, Is.EqualTo(World.Member.Id), "blocked.by");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "the status is unchanged");
            Assert.That(after.BlockedReason, Is.EqualTo(Reason), "stored reason");
            Assert.That(after.BlockedBy, Is.EqualTo(World.Member.Id), "stored by");
        });
    }

    [TestCase(0)]
    [TestCase(501)]
    [Category("AC12"), Category("TP-107"), Category("TC-BRD-091")]
    public async Task Should_Answer400NamingReasonAndStoreNothing_When_TheReasonIsEmptyOrOver500(int length)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Bad reason");
        var actionsBefore = await BoardRows.ActionsAboutAsync(World.Company, await Stage.IssueIdAsync(key), Cancellation);

        var response = await MemberIssues.BlockRawAsync(key, new string('a', length), Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var actionsAfter = await BoardRows.ActionsAboutAsync(World.Company, await Stage.IssueIdAsync(key), Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "reason"), Is.Not.Empty, $"errors on reason for {length} characters");
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
            Assert.That(actionsAfter, Is.EqualTo(actionsBefore), "no history entry");
        });
    }

    [Test, Category("AC12"), Category("TP-107"), Category("TC-BRD-091")]
    public async Task Should_Answer400NamingReason_When_TheReasonIsAbsent()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "No reason");

        var response = await MemberIssues.BlockRawAsync(key, new CaseBody(), Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "reason"), Is.Not.Empty);
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
        });
    }

    [TestCase(1)]
    [TestCase(500)]
    [Category("AC12"), Category("TP-107"), Category("TC-BRD-091")]
    public async Task Should_StoreTheWholeReason_When_ItIsOneToFiveHundredCharacters(int length)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Good reason");
        var reason = new string('a', length);

        var response = await MemberIssues.BlockRawAsync(key, reason, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.BlockedReason, Is.EqualTo(reason), $"stored reason of {length} characters");
        });
    }

    [Test, Category("AC12"), Category("TP-108"), Category("TC-BRD-055")]
    public async Task Should_ReplaceTheReasonAndRestampSince_When_AnIssueAlreadyBlockedIsBlockedAgain()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Blocked twice");
        await MemberIssues.BlockAsync(key, Reason, Cancellation);
        await Seed.BackdateIssueBlockRowAsync(World.Company, key, Cancellation);
        var first = (await MemberIssues.GetAsync(key, Cancellation)).Blocked;
        Assert.That(first, Is.Not.Null, "the first block is read back");

        var second = await Api.Issues(World.Peer.Token).BlockAsync(key, "Other reason", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(second.Blocked?.Reason, Is.EqualTo("Other reason"), "reason");
            Assert.That(second.Blocked?.Since, Is.GreaterThan(first!.Since), "since is restamped");
            Assert.That(second.Blocked?.By?.Id, Is.EqualTo(World.Peer.Id), "by");
        });
    }

    [Test, Category("AC12"), Category("TP-109"), Category("TC-BRD-056")]
    public async Task Should_ClearTheMarkAndLeaveTheStatus_When_AnIssueIsUnblocked()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Unblock me");
        await Stage.MarkBlockedAsync(key);
        var before = await BoardRows.MarksAsync(World.Company, key, Cancellation);

        var response = await MemberIssues.UnblockRawAsync(key, Cancellation);

        var after = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<Issue>(response).Blocked, Is.Null, "blocked");
            Assert.That(after.BlockedAt, Is.Null, "stored mark");
            Assert.That(after.BlockedReason, Is.Null, "stored reason");
            Assert.That(after.StatusId, Is.EqualTo(before.StatusId), "the status is unchanged");
        });
    }

    [Test, Category("AC12"), Category("TP-110"), Category("TC-BRD-056")]
    public async Task Should_ChangeNothingAndRecordNothing_When_AnIssueThatIsNotBlockedIsUnblocked()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Never blocked");
        var issueId = await Stage.IssueIdAsync(key);
        await Seed.OutboxIssuesChangedSentRowsAsync(World.Company, Cancellation);
        var actionsBefore = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);

        var response = await MemberIssues.UnblockRawAsync(key, Cancellation);

        var actionsAfter = await BoardRows.ActionsAboutAsync(World.Company, issueId, Cancellation);
        var pending = await BoardRows.PendingIssuesChangedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(ApiClient.Deserialize<Issue>(response).Blocked, Is.Null, "blocked");
            Assert.That(actionsAfter, Is.EqualTo(actionsBefore), "no history entry");
            Assert.That(pending, Is.Zero, "no outbox event");
        });
    }

    [Test, Category("AC12"), Category("TP-111"), Category("TC-BRD-057")]
    public async Task Should_Answer422IssueDoneAndSetNoMark_When_TheIssueIsInTheDoneRoleStatus()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.DONE, "Finished work");

        var response = await MemberIssues.BlockRawAsync(key, Reason, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("issue-done"));
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
        });
    }

    [Test, Category("AC12"), Category("TP-111"), Category("TC-BRD-057")]
    public async Task Should_Answer422IssueDoneAndSetNoMark_When_TheIssueIsInADoneKindStatusThatHoldsNoRole()
    {
        var wontDo = await Stage.AddWontDoAsync(World.Yard);
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Dropped work");
        await Stage.PutInStatusAsync(key, wontDo);

        var response = await MemberIssues.BlockRawAsync(key, Reason, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity), response.Content);
            Assert.That(ApiClient.Deserialize<Problem>(response).Type, Is.EqualTo("issue-done"));
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
        });
    }

    [TestCase(Via.Board)]
    [TestCase(Via.Transition)]
    [TestCase(Via.Include)]
    [Category("AC12"), Category("TP-112"), Category("TC-BRD-058")]
    public async Task Should_ClearTheMark_When_TheIssueEntersInRelease(Via via)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Blocked, then shipped", World.Yard.Backend, Placement.Tagged);
        await Stage.MarkBlockedAsync(key);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.IntoInReleaseAsync(key, via);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(IssueStatusRole.DONE), $"{key} status {marks.StatusName}");
            Assert.That(marks.BlockedAt, Is.Null, $"the mark after {via}");
            Assert.That(marks.BlockedReason, Is.Null, $"the reason after {via}");
        });
    }

    [TestCase(IssueStatusRole.TO_DO, IssueStatusRole.WORKING)]
    [TestCase(IssueStatusRole.WORKING, IssueStatusRole.IN_REVIEW)]
    [TestCase(IssueStatusRole.IN_REVIEW, IssueStatusRole.TO_DO)]
    [Category("AC12"), Category("TP-113"), Category("TC-BRD-058")]
    public async Task Should_KeepTheMark_When_ABlockedCardMovesToAnotherColumnShortOfInRelease(IssueStatusRole from, IssueStatusRole to)
    {
        var key = await Stage.CardAsync(World.Yard, from, "Blocked and moving", World.Yard.Backend, Placement.Tagged);
        await Stage.MarkBlockedAsync(key);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        var response = await moves.ByBoardAsync(key, to);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.StatusRole, Is.EqualTo(to), $"{key} status {marks.StatusName}");
            Assert.That(marks.BlockedReason, Is.EqualTo(Reason), "the reason is kept");
        });
    }

    [Test, Category("AC12"), Category("TP-114"), Category("TC-BRD-059")]
    public async Task Should_RecordIssueBlockedWithTheReason_When_AnIssueIsBlocked()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "History of a block");
        var issueId = await Stage.IssueIdAsync(key);

        await MemberIssues.BlockAsync(key, Reason, Cancellation);

        var changes = await BoardRows.ChangesOfAsync(World.Company, "issue.blocked", issueId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(changes, Has.Count.EqualTo(1), "issue.blocked rows");
            Assert.That(changes.SingleOrDefault(), Does.Contain(Reason), "the reason is in the entry");
        });
    }

    [Test, Category("AC12"), Category("TP-114"), Category("TC-BRD-059")]
    public async Task Should_RecordIssueUnblocked_When_AnIssueIsUnblocked()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "History of an unblock");
        await Stage.MarkBlockedAsync(key);
        var issueId = await Stage.IssueIdAsync(key);

        await MemberIssues.UnblockAsync(key, Cancellation);

        var changes = await BoardRows.ChangesOfAsync(World.Company, "issue.unblocked", issueId, Cancellation);
        Assert.That(changes, Has.Count.EqualTo(1), "issue.unblocked rows");
    }

    [Test, Category("AC12"), Category("TP-114"), Category("TC-BRD-059")]
    public async Task Should_RecordIssueUnblocked_When_EnteringInReleaseClearsTheMark()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Cleared by Done", World.Yard.Backend, Placement.Tagged);
        await Stage.MarkBlockedAsync(key);
        var issueId = await Stage.IssueIdAsync(key);
        var moves = await Stage.MovesAsync(World.Yard, World.Member.Token);

        await moves.ByBoardAsync(key, IssueStatusRole.DONE);

        var changes = await BoardRows.ChangesOfAsync(World.Company, "issue.unblocked", issueId, Cancellation);
        Assert.That(changes, Has.Count.EqualTo(1), "issue.unblocked rows");
    }

    [Test, Category("AC12"), Category("TP-116"), Category("TC-BRD-060")]
    public async Task Should_ListOnlyBlockedIssues_When_BlockedIsTrue()
    {
        var keys = await ThreeIssuesTwoBlockedAsync();

        var listed = await MemberIssues.ListAsync(World.Yard.Id, Cancellation, ("blocked", "true"));

        Assert.That(listed.Select(issue => issue.Key).Order(), Is.EqualTo(keys.Blocked.Order()));
    }

    [Test, Category("AC12"), Category("TP-116"), Category("TC-BRD-060")]
    public async Task Should_ListOnlyTheOthers_When_BlockedIsFalse()
    {
        var keys = await ThreeIssuesTwoBlockedAsync();

        var listed = await MemberIssues.ListAsync(World.Yard.Id, Cancellation, ("blocked", "false"));

        Assert.That(listed.Select(issue => issue.Key).Order(), Is.EqualTo(keys.Open.Order()));
    }

    [Test, Category("AC12"), Category("TP-116"), Category("TC-BRD-060")]
    public async Task Should_ListAllOfThem_When_BlockedIsAbsent()
    {
        var keys = await ThreeIssuesTwoBlockedAsync();

        var listed = await MemberIssues.ListAsync(World.Yard.Id, Cancellation);

        Assert.That(listed.Select(issue => issue.Key).Order(), Is.EqualTo(keys.Blocked.Concat(keys.Open).Order()));
    }

    [TestCase("")]
    [Category("AC12"), Category("TP-117")]
    public async Task Should_Answer401_When_BlockIsCalledWithoutAToken(string token)
    {
        var response = await Api.Issues(token).BlockRawAsync("YRD-1", Reason, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }

    [TestCase("")]
    [Category("AC12"), Category("TP-117")]
    public async Task Should_Answer401_When_UnblockIsCalledWithoutAToken(string token)
    {
        var response = await Api.Issues(token).UnblockRawAsync("YRD-1", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
    }

    [TestCase("NoGrant")]
    [TestCase("Outsider")]
    [Category("AC12"), Category("TP-117"), Category("TC-BRD-080")]
    public async Task Should_Answer404AndMarkNothing_When_ACallerWhoCannotSeeTheProjectBlocks(string actor)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Not yours to block");

        var response = await Api.Issues(Actor(actor).Token).BlockRawAsync(key, Reason, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{actor}: {response.Content}");
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
        });
    }

    [TestCase("NoGrant")]
    [TestCase("Outsider")]
    [Category("AC12"), Category("TP-117"), Category("TC-BRD-080")]
    public async Task Should_Answer404AndKeepTheMark_When_ACallerWhoCannotSeeTheProjectUnblocks(string actor)
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Not yours to unblock");
        await Stage.MarkBlockedAsync(key);

        var response = await Api.Issues(Actor(actor).Token).UnblockRawAsync(key, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"{actor}: {response.Content}");
            Assert.That(marks.BlockedReason, Is.EqualTo(Reason), "the mark is kept");
        });
    }

    [Test, Category("AC12"), Category("TP-118"), Category("TC-BRD-081")]
    public async Task Should_BlockAndUnblock_When_TheCallerIsACiCredential()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Blocked by a pipeline");
        var ci = Api.Issues(World.Ci.Token);

        var blocked = await ci.BlockRawAsync(key, Reason, Cancellation);
        var unblocked = await ci.UnblockRawAsync(key, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(blocked.StatusCode, Is.EqualTo(HttpStatusCode.OK), blocked.Content);
            Assert.That(unblocked.StatusCode, Is.EqualTo(HttpStatusCode.OK), unblocked.Content);
        });
    }

    [Test, Category("AC12"), Category("TP-119"), Category("TC-BRD-084")]
    public async Task Should_WriteTheIssuesChangedEventWithTheMark_When_AnIssueIsBlocked()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Event with the mark");
        await Seed.OutboxIssuesChangedSentRowsAsync(World.Company, Cancellation);

        var response = await MemberIssues.BlockRawAsync(key, Reason, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var pending = await BoardRows.PendingIssuesChangedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That(marks.BlockedReason, Is.EqualTo(Reason), "the mark");
            Assert.That(pending, Is.EqualTo(1), "tracker.issues_changed rows written by the block");
        });
    }

    [Test, Category("AC12"), Category("TP-119"), Category("TC-BRD-084")]
    public async Task Should_WriteNoEventAndNoMark_When_TheBlockIsRefusedWith400()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Refused block");
        await Seed.OutboxIssuesChangedSentRowsAsync(World.Company, Cancellation);

        var response = await MemberIssues.BlockRawAsync(key, string.Empty, Cancellation);

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var pending = await BoardRows.PendingIssuesChangedAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(marks.BlockedAt, Is.Null, "no mark");
            Assert.That(pending, Is.Zero, "no event");
        });
    }

    [Test, Category("AC12"), Category("TP-120"), Category("TC-BRD-087")]
    public async Task Should_LeaveOneMarkAndAnswerNo500_When_TwoPeopleBlockOneIssueAtOnce()
    {
        var key = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Two blockers");
        var issueId = await Stage.IssueIdAsync(key);

        var responses = await Task.WhenAll(
            MemberIssues.BlockRawAsync(key, "Reason A", Cancellation),
            Api.Issues(World.Peer.Token).BlockRawAsync(key, "Reason B", Cancellation));

        var marks = await BoardRows.MarksAsync(World.Company, key, Cancellation);
        var changes = await BoardRows.ChangesOfAsync(World.Company, "issue.blocked", issueId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(responses.Select(response => response.StatusCode), Is.EqualTo(new[] { HttpStatusCode.OK, HttpStatusCode.OK }), "last write wins");
            Assert.That(new[] { "Reason A", "Reason B" }, Does.Contain(marks.BlockedReason), "one mark, one of the two reasons");
            Assert.That(changes, Has.Count.EqualTo(2), "history holds both");
        });
    }

    private async Task<(IReadOnlyList<string> Blocked, IReadOnlyList<string> Open)> ThreeIssuesTwoBlockedAsync()
    {
        var first = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Blocked one");
        var second = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Blocked two");
        var third = await Stage.CardAsync(World.Yard, IssueStatusRole.WORKING, "Not blocked");
        await Stage.MarkBlockedAsync(first);
        await Stage.MarkBlockedAsync(second);
        return ([first, second], [third]);
    }
}
