using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Acceptance.Cut;
using Tcms.IntegrationTests.Acceptance.Stacks;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Testing;

/// <summary>
/// The must-test mark and Start testing (spec <c>docs/specs/2026-12-20-test-and-close-a-release-design.md</c>, AC10's Start testing, AC12 and
/// the API half of AC21; AC4 where only a person removes a mark).
/// </summary>
public sealed class MustTestAndStartTests : VerdictTest
{
    [Test, Category("AC12"), Category("AC21"), Category("TP-032")]
    public async Task Should_MarkMustTestAndKeepTheHistory_When_AMemberAnAssistantOrCiMarksIt()
    {
        var keys = await VerdictCutAsync(3);
        (StackActor Actor, string Key)[] rows =
            [(World.Member, keys[0]), (World.MemberAssistant, keys[1]), (World.Ci, keys[2])];
        var task = await Api.Issues(World.Manager.Token).TypeIdAsync(World.Project, "Task", Cancellation);

        var marked = new List<bool>();
        foreach (var (actor, key) in rows)
        {
            marked.Add((await Api.Issues(actor.Token).UpdateAsync(key, VerdictBodies.MustTest(true), Cancellation)).MustTest);
        }

        var filed = await Api.Issues(World.Ci.Token)
            .CreateAsync(IssueBodies.New(World.Project, task, "Lock after five tries").With("mustTest", true), Cancellation);
        var filedRead = await Api.Issues(World.Member.Token).GetAsync(filed.Key, Cancellation);
        var contents = await ContentsAsync(Release);
        var history = new List<IReadOnlyList<AuditRow>>();
        foreach (var (_, key) in rows)
        {
            history.Add(await VerdictRecordsAboutAsync("issue.must_test_changed", await VerdictIssueIdAsync(key)));
        }

        Assert.That(history.Select(changes => changes.Count), Is.EqualTo(new[] { 1, 1, 1 }), "one history row per change");
        Assert.Multiple(() =>
        {
            Assert.That(marked, Is.All.True);
            Assert.That(filed.MustTest, Is.True, "filed already marked");
            Assert.That(filedRead.MustTest, Is.True);
            Assert.That(keys.Select(key => Row(contents, key).MustTest), Is.All.True, "the release reads show it");
            Assert.That(history[0][0].ActorUserId, Is.EqualTo(World.Member.Id));
            Assert.That(history[0][0].ActorTokenId, Is.Null);
            Assert.That(history[1][0].ActorUserId, Is.EqualTo(World.Member.Id), "the assistant acts for its owner");
            Assert.That(history[1][0].ActorTokenId, Is.Not.Null);
            Assert.That(history[2][0].ActorTokenId, Is.Not.Null);
        });
    }

    [Test, Category("AC4"), Category("AC12"), Category("TP-033")]
    public async Task Should_LetOnlyAPersonRemoveTheMark_When_TheReleaseIsCut()
    {
        var cut = (await VerdictCutAsync(1))[0];
        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var open = await TaskInAsync(frontend, "Web: refund button");
        var unreleased = await FileAsync("Task", "API: currency");
        foreach (var key in new[] { cut, open, unreleased })
        {
            var issue = await Api.Issues(World.Member.Token).UpdateAsync(key, VerdictBodies.MustTest(true), Cancellation);
            Assert.That(issue.MustTest, Is.True, $"{key} is marked");
        }

        foreach (var name in new[] { "ManagerAssistant", "MemberAssistant", "Ci" })
        {
            var refused = await Api.Issues(Actor(name).Token).UpdateRawAsync(cut, VerdictBodies.MustTest(false), Cancellation);

            AssertProblem(refused, HttpStatusCode.Forbidden, "person-required");
        }

        var still = await Api.Issues(World.Member.Token).GetAsync(cut, Cancellation);
        var byMember = await Api.Issues(World.Member.Token).UpdateAsync(cut, VerdictBodies.MustTest(false), Cancellation);
        await Api.Issues(World.Member.Token).UpdateAsync(cut, VerdictBodies.MustTest(true), Cancellation);
        var byManager = await Api.Issues(World.Manager.Token).UpdateAsync(cut, VerdictBodies.MustTest(false), Cancellation);
        var onOpen = await Api.Issues(World.Ci.Token).UpdateAsync(open, VerdictBodies.MustTest(false), Cancellation);
        var onNone = await Api.Issues(World.MemberAssistant.Token)
            .UpdateAsync(unreleased, VerdictBodies.MustTest(false), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(still.MustTest, Is.True, "after the refusals");
            Assert.That(byMember.MustTest, Is.False);
            Assert.That(byManager.MustTest, Is.False);
            Assert.That(onOpen.MustTest, Is.False, "a token unmarks on an open release");
            Assert.That(onNone.MustTest, Is.False, "and on an issue in no release");
        });
    }

    [Test, Category("AC12"), Category("TP-034")]
    public async Task Should_MarkTheTaskAndNotItsStory_When_ATaskUnderAStoryIsMustTest()
    {
        var story = await FileAsync("Story", "Order history");
        await InAsync(story, Backend);
        await DoneAsync(story);
        var tasks = new List<string>();
        foreach (var title in new[] { "History query", "History export" })
        {
            var task = await FileAsync("Sub-task", title, parentKey: story);
            await InAsync(task, Backend);
            await DoneAsync(task);
            tasks.Add(task);
        }

        await CutAsync(Release);

        await Api.Issues(World.Member.Token).UpdateAsync(tasks[1], VerdictBodies.MustTest(true), Cancellation);
        var row = await VerdictRowAsync(story);

        Assert.Multiple(() =>
        {
            Assert.That(row.MustTest, Is.False, "the story's own mark");
            Assert.That(row.Tasks.Select(task => (task.Key, task.MustTest)), Is.EqualTo(new[] { (tasks[0], false), (tasks[1], true) }));
        });
    }

    [Test, Category("AC10"), Category("AC21"), Category("TP-035")]
    public async Task Should_StartTheAreaAndOwnItOnlyIfNobodyDid_When_TestingIsStarted()
    {
        await VerdictDoneAsync("API: refunds", Payments);
        await VerdictDoneAsync("API: password reset", Checkout);
        await VerdictDoneAsync("Order search", Search);
        await VerdictDoneAsync("Nightly cleanup");
        await CutAsync(Release);
        var member = new AreaClient(Api, World.Member.Token);
        await new AreaClient(Api, World.Manager.Token)
            .SetAreaAsync(Release, AreaBodies.Area(Payments, 1, World.Manager.Id, null), Cancellation);

        var unowned = await member.SetAreaAsync(Release, Start(Checkout, null), Cancellation);
        var owned = await member.SetAreaAsync(Release, Start(Payments, World.Manager.Id), Cancellation);
        var byAssistant = await new AreaClient(Api, World.MemberAssistant.Token)
            .SetAreaAsync(Release, Start(Search, null), Cancellation);
        var byCi = await new AreaClient(Api, World.Ci.Token).SetAreaRawAsync(Release, Start(null, null), Cancellation);
        var notAgain = await member.SetAreaAsync(
            Release, AreaBodies.Area(Checkout, 1, World.Member.Id, null).With("started", false), Cancellation);
        var absent = await member.SetAreaAsync(Release, AreaBodies.Area(Checkout, 1, World.Member.Id, null), Cancellation);
        var contents = await ContentsAsync(Release);

        var frontend = await Flow.StackAsync("Frontend", "3.1.0");
        var whileOpen = await member.SetAreaRawAsync(frontend.Release, Start(Payments, null), Cancellation);
        var closed = await Seed.ClosedReleaseRowAsync(
            World.Company, World.Project, frontend.Stack, "3.0.0", TargetNow.AddDays(-2), TargetNow.AddDays(-1), Cancellation);
        var whenClosed = await member.SetAreaRawAsync(closed, Start(Payments, null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(unowned.StartedAt, Is.EqualTo(TargetNow));
            Assert.That(unowned.Owner?.Id, Is.EqualTo(World.Member.Id), "starting an unowned area takes it");
            Assert.That(owned.StartedAt, Is.EqualTo(TargetNow));
            Assert.That(owned.Owner?.Id, Is.EqualTo(World.Manager.Id), "an owned area keeps its owner");
            Assert.That(byAssistant.StartedAt, Is.EqualTo(TargetNow));
            Assert.That(byAssistant.Owner?.Id, Is.EqualTo(World.Member.Id), "the assistant's owner");
            Assert.That(byCi.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), byCi.Content);
            Assert.That(notAgain.StartedAt, Is.EqualTo(TargetNow), "started false leaves the start");
            Assert.That(absent.StartedAt, Is.EqualTo(TargetNow), "and so does no started");
            Assert.That(AreaOf(contents, Checkout).StartedAt, Is.EqualTo(TargetNow), "the contents show it");
            Assert.That(AreaOf(contents, Payments).StartedAt, Is.EqualTo(TargetNow));
            Assert.That(AreaOf(contents, Search).StartedAt, Is.EqualTo(TargetNow));
            Assert.That(AreaOf(contents, null).StartedAt, Is.Null, "the area CI was refused");
            Assert.That(AreaOf(contents, null).Owner, Is.Null);
            AssertProblem(whileOpen, HttpStatusCode.UnprocessableEntity, "release-not-cut");
            AssertProblem(whenClosed, HttpStatusCode.UnprocessableEntity, "release-frozen");
        });
    }

    /// <summary>Start testing on part 1 of the area, sending the owner it should now have.</summary>
    private static CaseBody Start(Guid? areaId, Guid? ownerId) => AreaBodies.Area(areaId, 1, ownerId, null).With("started", true);

    private static ReleaseArea AreaOf(ReleaseContents contents, Guid? areaId) =>
        contents.ReleaseAreas.Single(area => area.AreaId == areaId && area.Part == 1);
}
