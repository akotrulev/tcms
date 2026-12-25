using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Workspace;

/// <summary>
/// <c>getReleaseChanges</c> (spec <c>docs/specs/2026-12-25-sprint-and-testing-workspace-design.md</c>, "Changes since
/// yesterday"). December 2026's 21st is a Monday.
/// </summary>
public sealed class ReleaseChangesTests : ProofChangesTest
{
    [Test, Category("AC20")]
    public async Task Should_ListTheSevenKindsSinceFriday_When_ItIsReadOnAMonday()
    {
        At(Utc(2026, 12, 16, 10));
        var web = await StackAsync("Web", "2.4.0");
        var added = await FileAsync("Added");
        var built = await FileAsync("Built");
        var removed = await FileAsync("Removed");
        var blocked = await FileAsync("Blocked");
        var unblocked = await FileAsync("Unblocked");
        var tested = await FileAsync("Tested");
        var early = await FileAsync("Blocked on Thursday");
        foreach (var key in new[] { built, removed, blocked, unblocked, tested, early })
        {
            await ProofTargetAsync(key, web);
        }

        await Ai.Issues(await ProofMiloAsync()).IncludeAsync(removed, Cancellation);
        await ProofBlockAsync(unblocked);
        var failed = await ProofCaseAsync("Fails on Friday");
        var passed = await ProofCaseAsync("Passes on Friday");
        var thursdays = await ProofCaseAsync("Passed on Thursday");
        var fixedLater = await ProofCaseAsync("Failed on Thursday, passed on Friday");
        var rerun = await ProofCaseAsync("Failed and then passed on Friday");
        var skipped = await ProofCaseAsync("Skipped on Friday");
        await ProofLinkAsync(tested, failed, passed, thursdays, fixedLater, rerun, skipped);

        At(Utc(2026, 12, 17, 23, 59));
        await ProofBlockAsync(early);
        var thursdayRun = await ProofRunAsync("Thursday", thursdays, fixedLater, rerun);
        await ProofRecordAsync(thursdayRun, thursdays, "PASSED");
        await ProofRecordAsync(thursdayRun, fixedLater, "FAILED");

        At(Utc(2026, 12, 18));
        await ProofTargetAsync(added, web);
        At(Utc(2026, 12, 18, 10, 1));
        await Ai.Issues(await ProofMiloAsync()).IncludeAsync(built, Cancellation);
        At(Utc(2026, 12, 18, 10, 2));
        await Ai.Issues(await ProofMiloAsync()).UpdateAsync(removed, new CaseBody().With("release", "NONE"), Cancellation);
        At(Utc(2026, 12, 18, 10, 3));
        await ProofBlockAsync(blocked);
        At(Utc(2026, 12, 18, 10, 4));
        await ProofUnblockAsync(unblocked);
        var fridayRun = await ProofRunAsync("Friday", failed, passed, fixedLater, rerun, skipped);
        At(Utc(2026, 12, 18, 10, 5));
        await ProofRecordAsync(fridayRun, failed, "FAILED");
        At(Utc(2026, 12, 18, 10, 6));
        await ProofRecordAsync(fridayRun, passed, "PASSED");
        At(Utc(2026, 12, 18, 10, 7));
        await ProofRecordAsync(fridayRun, fixedLater, "PASSED");
        At(Utc(2026, 12, 18, 10, 8));
        await ProofRecordAsync(fridayRun, rerun, "FAILED");
        await ProofRecordAsync(fridayRun, skipped, "SKIPPED");
        At(Utc(2026, 12, 18, 10, 9));
        await ProofRecordAsync(await ProofRunAsync("Friday again", rerun), rerun, "PASSED");

        At(Utc(2026, 12, 21, 9));
        var changes = await ProofChangesAsync(web.Release);

        Assert.Multiple(() =>
        {
            Assert.That((changes.From, changes.To), Is.EqualTo((Utc(2026, 12, 18), Utc(2026, 12, 21, 9))));
            Assert.That(
                changes.Items.Select(item => (item.Kind, item.At, item.IssueKey, item.CaseKey, item.Title)),
                Is.EqualTo(new (ReleaseChangeKind, DateTimeOffset, string?, string?, string)[]
                {
                    (ReleaseChangeKind.CASE_PASSED, Utc(2026, 12, 18, 10, 9), tested, rerun.Key, rerun.Title),
                    (ReleaseChangeKind.CASE_PASSED, Utc(2026, 12, 18, 10, 7), tested, fixedLater.Key, fixedLater.Title),
                    (ReleaseChangeKind.CASE_PASSED, Utc(2026, 12, 18, 10, 6), tested, passed.Key, passed.Title),
                    (ReleaseChangeKind.CASE_FAILED, Utc(2026, 12, 18, 10, 5), tested, failed.Key, failed.Title),
                    (ReleaseChangeKind.ISSUE_UNBLOCKED, Utc(2026, 12, 18, 10, 4), unblocked, null, "Unblocked"),
                    (ReleaseChangeKind.ISSUE_BLOCKED, Utc(2026, 12, 18, 10, 3), blocked, null, "Blocked"),
                    (ReleaseChangeKind.ISSUE_REMOVED, Utc(2026, 12, 18, 10, 2), removed, null, "Removed"),
                    (ReleaseChangeKind.ISSUE_BUILT, Utc(2026, 12, 18, 10, 1), built, null, "Built"),
                    (ReleaseChangeKind.ISSUE_ADDED, Utc(2026, 12, 18), added, null, "Added"),
                }));
            Assert.That(
                changes.Items.Select(item => (item.By.Kind, item.By.User?.Id)),
                Is.All.EqualTo((HomeActorKind.PERSON, (Guid?)World.Milo)));
            Assert.That(changes.Total, Is.EqualTo(9));
        });
    }

    [Test, Category("AC20")]
    public async Task Should_StartAtYesterdaysMidnight_When_ItIsReadInTheMiddleOfTheWeek()
    {
        At(Utc(2026, 12, 16, 10));
        var web = await StackAsync("Web", "2.4.0");
        var before = await FileAsync("Blocked on Tuesday");
        var after = await FileAsync("Blocked on Wednesday");
        await ProofTargetAsync(before, web);
        await ProofTargetAsync(after, web);
        At(Utc(2026, 12, 22, 23, 59, 59));
        await ProofBlockAsync(before);
        At(Utc(2026, 12, 23));
        await ProofBlockAsync(after);

        At(Utc(2026, 12, 24, 9));
        var changes = await ProofChangesAsync(web.Release);

        Assert.Multiple(() =>
        {
            Assert.That(changes.From, Is.EqualTo(Utc(2026, 12, 23)));
            Assert.That(changes.Items.Select(item => item.IssueKey), Is.EqualTo(new[] { after }));
        });
    }

    [Test, Category("AC20")]
    public async Task Should_ServeTheNewestHundredAndCountAll_When_MoreThanAHundredThingsChanged()
    {
        At(Utc(2026, 12, 16, 10));
        var web = await StackAsync("Web", "2.4.0");
        var key = await FileAsync("Flapping");
        await ProofTargetAsync(key, web);
        At(Utc(2026, 12, 18, 9));
        for (var round = 0; round < 51; round++)
        {
            Minute();
            await ProofBlockAsync(key);
            Minute();
            await ProofUnblockAsync(key);
        }

        var changes = await ProofChangesAsync(web.Release);

        Assert.Multiple(() =>
        {
            Assert.That(changes.Items, Has.Count.EqualTo(100));
            Assert.That(changes.Total, Is.EqualTo(102));
            Assert.That(changes.Items[0].Kind, Is.EqualTo(ReleaseChangeKind.ISSUE_UNBLOCKED));
            Assert.That(changes.Items.Select(item => item.At), Is.Ordered.Descending);
        });
    }

    [Test, Category("AC20")]
    public async Task Should_SayAddedAndBuiltByAPullRequest_When_AMergeFinishesAnUntargetedIssue()
    {
        At(Utc(2026, 12, 16, 10));
        var hook = await ConnectRepositoryAsync();
        var key = await FileAsync("Merged");
        At(Utc(2026, 12, 17, 9));

        await MergeAsync(hook, 7, key);

        var placement = await new StackProbe(Suite.OwnerConnectionString).PlacementAsync(World.Company, key, Cancellation);
        var changes = await ProofChangesAsync(placement.ReleaseId!.Value);
        Assert.Multiple(() =>
        {
            Assert.That(
                changes.Items.Select(item => (item.Kind, item.IssueKey, item.By.Kind, item.By.User)),
                Is.EqualTo(new[]
                {
                    (ReleaseChangeKind.ISSUE_ADDED, key, HomeActorKind.PULL_REQUEST, (UserRef?)null),
                    (ReleaseChangeKind.ISSUE_BUILT, key, HomeActorKind.PULL_REQUEST, (UserRef?)null),
                }));
            Assert.That(changes.Total, Is.EqualTo(2));
        });
    }
}
