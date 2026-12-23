using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tracker.Releases.Packs;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>When writing is asked for, of which parts and entries, and what is recorded (plan 044 §2).</summary>
[TestFixture]
public sealed class PackWriteRequestsTests
{
    private static readonly Guid Project = new("01900000-0000-7000-8000-000000000001");
    private static readonly Guid Release = new("01900000-0000-7000-8000-000000000002");
    private static readonly Guid Milo = new("01900000-0000-7000-8000-000000000003");
    private static readonly DateTimeOffset Started = new(2026, 12, 23, 10, 0, 0, TimeSpan.Zero);
    private static readonly PackWritePart PaymentsOne = new(PackViews.Payments, 1);
    private static readonly PackWritePart PaymentsTwo = new(PackViews.Payments, 2);
    private static readonly PackWritePart NoArea = new(null, 1);

    [Test]
    public void Should_AskForEveryPart_When_TheBodyIsEmpty()
    {
        PackWriteRules.TryRead(new PackWriteBody(null, null, null, null), out var ask, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ask!.Part, Is.Null);
            Assert.That(ask.Keys, Is.Empty);
            Assert.That(ask.Redraft, Is.False);
        });
    }

    [Test]
    public void Should_ReadThePartTheKeysAndTheRedraft_When_AllAreSent()
    {
        PackWriteRules.TryRead(new PackWriteBody(null, 2, [" PAY-1 "], true), out var ask, out _);

        Assert.Multiple(() =>
        {
            Assert.That(ask!.Part, Is.EqualTo(new PackWritePart(null, 2)));
            Assert.That(ask.Keys, Is.EquivalentTo(new[] { "PAY-1" }));
            Assert.That(ask.Redraft, Is.True);
        });
    }

    [Test]
    public void Should_RefuseTheBody_When_NoneIsSent()
    {
        PackWriteRules.TryRead(null, out _, out var refused);

        Assert.That(refused!.Keys, Is.EqualTo(new[] { "body" }));
    }

    [TestCase(0, false, null, "part")]
    [TestCase(null, true, null, "redraft")]
    [TestCase(1, false, "  ", "keys")]
    [TestCase(1, false, null, "keys")]
    public void Should_RefuseTheOneMember_When_ItIsWrong(int? part, bool redraft, string? key, string field)
    {
        IReadOnlyList<string?>? keys = field == "keys" ? [key] : null;

        PackWriteRules.TryRead(new PackWriteBody(null, part, keys, redraft), out _, out var refused);

        Assert.That(refused!.Keys, Is.EqualTo(new[] { field }));
    }

    [Test]
    public void Should_RefuseTheArea_When_NoPartIsNamedWithIt()
    {
        PackWriteRules.TryRead(new PackWriteBody(PackViews.Payments, null, null, null), out _, out var refused);

        Assert.That(refused!.Keys, Is.EqualTo(new[] { "areaId" }));
    }

    [TestCase("PAY-1", false, true, 1, true, Description = "named, held")]
    [TestCase("PAY-2", true, false, 1, true, Description = "the part is redrafted")]
    [TestCase("PAY-2", true, true, 1, false, Description = "a redraft of the part skips a held entry")]
    [TestCase("PAY-2", true, false, 2, false, Description = "another part")]
    [TestCase("PAY-2", false, false, 1, false, Description = "nothing asked of it")]
    public void Should_MarkTheEntry_When_TheRequestNamesItOrRedraftsItsPart(
        string key, bool redraft, bool held, int part, bool marked)
    {
        var ask = new PackWriteAsk(PaymentsOne, new HashSet<string> { "PAY-1" }, redraft);

        Assert.That(PackWriteRules.Marks(ask, PackViews.Listed(key, PackViews.Payments, part), held), Is.EqualTo(marked));
    }

    [Test]
    public void Should_ListThePartsWithSomethingToWriteInTheReleasesOrder_When_NoneIsNamed() =>
        Assert.That(
            PackWriteRules.PartsToWrite(ThreeParts(), new HashSet<string> { "PAY-3", "PAY-1" }, only: null),
            Is.EqualTo(new[] { PaymentsOne, NoArea }));

    [Test]
    public void Should_ListOnlyTheNamedPart_When_OthersHaveSomethingToWriteToo() =>
        Assert.That(
            PackWriteRules.PartsToWrite(ThreeParts(), new HashSet<string> { "PAY-1", "PAY-2" }, PaymentsTwo),
            Is.EqualTo(new[] { PaymentsTwo }));

    [Test]
    public void Should_ListNothing_When_TheNamedPartIsWritten() =>
        Assert.That(PackWriteRules.PartsToWrite(ThreeParts(), new HashSet<string> { "PAY-1" }, PaymentsTwo), Is.Empty);

    [Test]
    public void Should_AskAgain_When_TheRunWroteOneAndOneIsMissing() =>
        Assert.That(PackWriteRules.AsksAgain([Written(), null], Started.UtcDateTime), Is.True);

    [Test]
    public void Should_AskAgain_When_TheRunWroteOneAndOneIsMarked()
    {
        var marked = Written(minutes: -5);
        marked.AskRedraft(Started);

        Assert.That(PackWriteRules.AsksAgain([Written(), marked], Started.UtcDateTime), Is.True);
    }

    [Test]
    public void Should_AskNoMore_When_EveryEntryIsWritten() =>
        Assert.That(PackWriteRules.AsksAgain([Written(), Written(minutes: -5)], Started.UtcDateTime), Is.False);

    [Test]
    public void Should_AskNoMore_When_TheRunWroteNothing() =>
        Assert.That(PackWriteRules.AsksAgain([Written(minutes: -5), null], Started.UtcDateTime), Is.False);

    [Test]
    public void Should_AskNoMore_When_TheOnlyWriteSinceItBeganIsAPersons() =>
        Assert.That(PackWriteRules.AsksAgain([Written(held: true), null], Started.UtcDateTime), Is.False);

    [Test]
    public void Should_RecordTheRequest_When_ThereArePartsToWrite()
    {
        var outbox = Substitute.For<IOutbox>();

        PackWriteRequests.Announce(outbox, Project, Release, [NoArea], Milo, unattended: false);

        outbox.Received(1).Record(
            "release", Release, "tracker.pack_write_requested",
            Arg.Is<PackWriteRequested>(sent => sent!.ProjectId == Project && sent.ReleaseId == Release
                && sent.Parts.SequenceEqual(new[] { NoArea }) && sent.RequestedBy == Milo && !sent.Unattended));
    }

    [Test]
    public void Should_RecordNothing_When_NoPartIsToWrite()
    {
        var outbox = Substitute.For<IOutbox>();

        PackWriteRequests.Announce(outbox, Project, Release, [], null, unattended: true);

        Assert.That(outbox.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public void Should_RecordTheCancellation_When_AReleaseCloses()
    {
        var outbox = Substitute.For<IOutbox>();

        PackWriteRequests.Cancel(outbox, Release);

        outbox.Received(1).Record("release", Release, "tracker.pack_write_cancelled", new PackWriteCancelled(Release));
    }

    [Test]
    public void Should_NameTheMembersTheConsumerReads_When_ARequestIsSerialized()
    {
        var sent = JsonSerializer.Serialize(
            new PackWriteRequested(Project, Release, [PaymentsTwo], Milo, true), TcmsJson.Options);

        Assert.That(
            sent,
            Is.EqualTo(
                $$"""{"projectId":"{{Project}}","releaseId":"{{Release}}","parts":[{"areaId":"{{PackViews.Payments}}","part":2}],"requestedBy":"{{Milo}}","unattended":true}"""));
    }

    [Test]
    public void Should_ReadTheProducersMembers_When_ARunsEndArrives()
    {
        var sent = $$"""{"projectId":"{{Project}}","releaseId":"{{Release}}","part":2,"requestedBy":"{{Milo}}","unattended":false,"startedAt":"2026-12-23T10:00:00+00:00"}""";

        var read = JsonSerializer.Deserialize<PackJobFinished>(sent, TcmsJson.Options);

        Assert.That(read, Is.EqualTo(new PackJobFinished(Project, Release, null, 2, Milo, false, Started)));
    }

    [Test]
    public async Task Should_HandleARunsEnd_When_TheModuleIsAdded()
    {
        await using var provider = TrackerServices.Build();

        var handled = provider.GetServices<OutboxHandlerRegistration>().Select(registration => registration.EventType);

        Assert.That(handled, Does.Contain("assist.pack_job_finished"));
    }

    private static Tcms.Http.Contract.ReleaseContents ThreeParts() => PackViews.Contents(
        [
            PackViews.Listed("PAY-1", PackViews.Payments, 1),
            PackViews.Listed("PAY-2", PackViews.Payments, 2),
            PackViews.Listed("PAY-3"),
        ],
        [PackViews.Area(PackViews.Payments, 1), PackViews.Area(PackViews.Payments, 2), PackViews.Area(null, 1)]);

    private static ReleasePackEntryRow Written(int minutes = 1, bool held = false) => ReleasePackEntryRow.Write(
        Guid.Empty, Guid.Empty, Project, Release, Guid.Empty, "Check it.", "[]", false, null, "v1", Milo, held,
        Started.AddMinutes(minutes));
}
