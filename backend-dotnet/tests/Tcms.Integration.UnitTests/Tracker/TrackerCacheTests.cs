using Microsoft.Extensions.Time.Testing;
using Tcms.Http.Contract;
using Tcms.Integration.Tracker;

namespace Tcms.Integration.UnitTests.Tracker;

/// <summary>The Java <c>TrackerCacheTest</c>: one person's answer is never served to another.</summary>
[TestFixture]
public sealed class TrackerCacheTests
{
    private const string IssueId = "10042";

    private static readonly Guid UserA = new("d9000000-0000-4000-8000-00000000000a");
    private static readonly Guid UserB = new("d9000000-0000-4000-8000-00000000000b");
    private static readonly Guid Binding = new("d9001000-0000-4000-8000-000000000001");
    private static readonly Guid OtherBinding = new("d9001000-0000-4000-8000-000000000002");

    private FakeTimeProvider time = null!;
    private TrackerCache cache = null!;
    private int fetches;

    [SetUp]
    public void SetUp()
    {
        time = new FakeTimeProvider(new DateTimeOffset(2026, 8, 29, 10, 0, 0, TimeSpan.Zero));
        cache = new TrackerCache(time);
        fetches = 0;
    }

    private static TrackerIssue Issue(string title) => new(
        Binding, IssueId, "PAY-991", TrackerProvider.JIRA_CLOUD, TrackerIssueStatusCategory.IN_PROGRESS, "In progress", title,
        "https://acme.atlassian.net/browse/PAY-991");

    private Task<TrackerIssue?> GetAsync(Guid user, string? title, Guid? binding = null, string issueId = IssueId) =>
        cache.GetAsync(
            user,
            binding ?? Binding,
            issueId,
            _ =>
            {
                fetches++;
                return Task.FromResult(title is null ? null : Issue(title));
            },
            CancellationToken.None);

    [Test]
    public async Task Should_FetchAgain_When_AnotherPersonAsksForTheSameIssue()
    {
        await GetAsync(UserA, "Fix the rounding");

        var forB = await GetAsync(UserB, null);

        Assert.Multiple(() =>
        {
            Assert.That(forB, Is.Null, "B must see no preview, never A's copy");
            Assert.That(fetches, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Should_CallOnce_When_TheSamePersonAsksInsideTheWindow()
    {
        for (var call = 0; call < 3; call++)
        {
            await GetAsync(UserA, "Fix the rounding");
            time.Advance(TimeSpan.FromSeconds(1));
        }

        Assert.That(fetches, Is.EqualTo(1));
    }

    [Test]
    public async Task Should_KeyByBinding_When_TwoHostsUseTheSameId()
    {
        await GetAsync(UserA, "Acme's issue");

        var other = await GetAsync(UserA, "Umbra's issue", OtherBinding);

        Assert.That(other?.Title, Is.EqualTo("Umbra's issue"));
    }

    [Test]
    public async Task Should_RememberARefusalOnlyBriefly_When_NothingWasVisible()
    {
        await GetAsync(UserB, null);
        time.Advance(TimeSpan.FromSeconds(5));
        await GetAsync(UserB, null);
        var insideTheWindow = fetches;
        time.Advance(TimeSpan.FromSeconds(6));

        var later = await GetAsync(UserB, "Now visible");

        Assert.Multiple(() =>
        {
            Assert.That(insideTheWindow, Is.EqualTo(1));
            Assert.That(later?.Title, Is.EqualTo("Now visible"));
        });
    }

    [Test]
    public async Task Should_FetchAgain_When_AHitExpires()
    {
        await GetAsync(UserA, "Fix the rounding");
        time.Advance(TimeSpan.FromSeconds(61));

        await GetAsync(UserA, "Fix the rounding");

        Assert.That(fetches, Is.EqualTo(2));
    }

    [Test]
    public async Task Should_DropOnlyThatPersonsAnswers_When_TheyAreForgotten()
    {
        await GetAsync(UserA, "A's view");
        await GetAsync(UserB, "B's view");

        cache.Forget(UserA);
        fetches = 0;
        await GetAsync(UserA, "A refetched");
        await GetAsync(UserB, "B refetched");

        Assert.That(fetches, Is.EqualTo(1));
    }

    [Test]
    public async Task Should_NotKeepTheAnswer_When_ThePersonWasForgottenWhileItWasBeingFetched()
    {
        await cache.GetAsync(
            UserA,
            Binding,
            IssueId,
            _ =>
            {
                cache.Forget(UserA);
                return Task.FromResult<TrackerIssue?>(Issue("read with the old token"));
            },
            CancellationToken.None);

        var next = await GetAsync(UserA, "read with the new one");

        Assert.That(next?.Title, Is.EqualTo("read with the new one"));
    }

    [Test]
    public async Task Should_DropTheLeastRecentlyUsed_When_TheCacheIsFull()
    {
        await GetAsync(UserA, "kept", issueId: "kept");
        await GetAsync(UserA, "dropped", issueId: "dropped");
        await GetAsync(UserA, "kept", issueId: "kept");
        for (var entry = 0; entry < TrackerCache.MaxEntries - 1; entry++)
        {
            await GetAsync(UserA, "filler", issueId: $"filler-{entry}");
        }

        fetches = 0;
        await GetAsync(UserA, "kept", issueId: "kept");
        await GetAsync(UserA, "dropped", issueId: "dropped");

        Assert.That(fetches, Is.EqualTo(1));
    }
}
