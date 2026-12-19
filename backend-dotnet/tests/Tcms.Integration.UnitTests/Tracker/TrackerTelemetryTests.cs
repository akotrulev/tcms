using System.Diagnostics.Metrics;
using Microsoft.Extensions.Time.Testing;
using Tcms.Integration.Tracker;

namespace Tcms.Integration.UnitTests.Tracker;

/// <summary>The §4 counters, and that none of them carries an id.</summary>
[TestFixture]
public sealed class TrackerTelemetryTests
{
    private static readonly Guid User = new("d9000000-0000-4000-8000-00000000000a");

    private readonly List<(string Instrument, string Tags)> measured = [];
    private MeterListener listener = null!;

    [SetUp]
    public void SetUp()
    {
        measured.Clear();
        listener = new MeterListener
        {
            InstrumentPublished = (instrument, meters) =>
            {
                if (instrument.Name.StartsWith("tcms.integration.", StringComparison.Ordinal))
                {
                    meters.EnableMeasurementEvents(instrument);
                }
            },
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) =>
            measured.Add((instrument.Name, string.Join(' ', tags.ToArray().Select(tag => $"{tag.Key}={tag.Value}")))));
        listener.Start();
    }

    [TearDown]
    public void TearDown() => listener.Dispose();

    [Test]
    public async Task Should_CountAMissAndThenAHit_When_AnIssueIsLookedUpTwice()
    {
        var cache = new TrackerCache(new FakeTimeProvider());

        await cache.GetAsync(User, User, "1", _ => Task.FromResult<Tcms.Http.Contract.TrackerIssue?>(null), CancellationToken.None);
        await cache.GetAsync(User, User, "1", _ => Task.FromResult<Tcms.Http.Contract.TrackerIssue?>(null), CancellationToken.None);

        Assert.That(
            measured,
            Is.EqualTo(new[] { ("tcms.integration.tracker.cache", "result=miss"), ("tcms.integration.tracker.cache", "result=hit") }));
    }

    [Test]
    public async Task Should_CountEveryCallByOutcome_When_TheFakeAnswersOrIsBroken()
    {
        var fake = new FakeTrackerAdapter();
        var credential = new TrackerCredential(Tcms.Http.Contract.TrackerProvider.JIRA_CLOUD, "https://a.example", "me", "s");
        await fake.VerifyAsync(credential, CancellationToken.None);
        fake.BreakHost("https://a.example", "down");

        Assert.That(
            () => fake.VerifyAsync(credential, CancellationToken.None),
            Throws.TypeOf<TrackerUnavailableException>().With.Message.EqualTo("down"));

        Assert.Multiple(() =>
        {
            Assert.That(fake.Calls, Is.EqualTo(1), "a broken host refuses before the call is counted");
            Assert.That(measured, Is.EqualTo(new[]
            {
                ("tcms.integration.tracker.calls", "provider=fake outcome=ok"),
                ("tcms.integration.tracker.calls", "provider=fake outcome=unavailable"),
            }));
        });
    }
}
