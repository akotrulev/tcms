using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http.Contract;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Releases;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The membership lock (plan 041 §2, TP-049) and the delete a frozen list refuses.</summary>
[TestFixture]
public sealed class ReleaseMembershipTests
{
    private static Func<Task<List<Guid>>> Reads(Queue<List<Guid>> answers) => () => Task.FromResult(answers.Dequeue());

    [Test]
    public async Task Should_ReadOnce_When_TheOpenReleaseIsLocked()
    {
        var answers = new Queue<List<Guid>>([[First], [Second]]);

        var locked = await ReleaseMembership.LockedOpenReleaseAsync(Reads(answers));

        Assert.Multiple(() =>
        {
            Assert.That(locked, Is.EqualTo(new[] { First }));
            Assert.That(answers, Has.Count.EqualTo(1), "reads not made");
        });
    }

    [Test]
    public async Task Should_FindTheNewRelease_When_TheReadWaitedOnACut()
    {
        var answers = new Queue<List<Guid>>([[], [Second]]);

        var locked = await ReleaseMembership.LockedOpenReleaseAsync(Reads(answers));

        Assert.That(locked, Is.EqualTo(new[] { Second }));
    }

    [Test]
    public async Task Should_ReadNoMoreThanTwice_When_TheStackHasNoOpenRelease()
    {
        var answers = new Queue<List<Guid>>([[], [], [Third]]);

        var locked = await ReleaseMembership.LockedOpenReleaseAsync(Reads(answers));

        Assert.Multiple(() =>
        {
            Assert.That(locked, Is.Empty);
            Assert.That(answers, Has.Count.EqualTo(1), "reads not made");
        });
    }

    [Test]
    public async Task Should_ShareTheOpenReleaseOutsideAnySubquery_When_TheLockingReadIsBuilt()
    {
        await using var services = TrackerServices.Build();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TcmsDbContext>();

        var sql = db.OpenReleaseForShare(First).ToQueryString();

        Assert.That(sql.TrimEnd(), Does.EndWith("WHERE stack_id = @p0 AND status = 'OPEN' FOR SHARE"));
    }

    private static ReleaseSlot Slot(ReleaseStatus status) => new(First, Second, "2.4.0", status);

    [TestCase(ReleaseStatus.CUT, "cut")]
    [TestCase(ReleaseStatus.CLOSED, "closed")]
    public void Should_RefuseTheDeleteAsFrozen_When_TheReleaseIsNoLongerOpen(ReleaseStatus status, string said)
    {
        var refusal = IssueReleaseRules.DeleteRefusal(Slot(status));

        Assert.Multiple(() =>
        {
            Assert.That(refusal?.Type, Is.EqualTo("release-frozen"));
            Assert.That(refusal?.Detail, Does.Contain($"release 2.4.0, which is {said}."));
        });
    }

    [Test]
    public void Should_AllowTheDelete_When_TheReleaseIsOpen() =>
        Assert.That(IssueReleaseRules.DeleteRefusal(Slot(ReleaseStatus.OPEN)), Is.Null);

    [Test]
    public void Should_AllowTheDelete_When_TheIssueHasNoRelease() =>
        Assert.That(IssueReleaseRules.DeleteRefusal(null), Is.Null);
}
