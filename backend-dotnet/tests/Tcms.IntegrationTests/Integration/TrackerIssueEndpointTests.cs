using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Integration;

/// <summary>
/// Tracker issues: availability, the per-user boundary and one issue per double-click — the port of the Java
/// <c>TrackerIssueEndpointTest</c>, one nested fixture per nested Java class. Each runs on a host of its own with
/// <c>Tcms:Integration:Tracker:Fake=true</c> (plan 029 D4), so no test reaches a tracker.
/// </summary>
public static class TrackerIssueEndpointTests
{
    [Category("DotnetOnly")]
    public abstract class TrackerIssueFixture : DotnetOnlyTest
    {
        private TcmsAppFactory? host;

        protected TcmsAppFactory Host => host ?? throw new InvalidOperationException("StartAHostOnTheFakeTracker has not run.");

        protected TrackerIssueWorld World { get; private set; } = null!;

        [OneTimeSetUp]
        public void StartAHostOnTheFakeTracker()
        {
            host = TcmsAppFactory.WithSettings(Postgres.AppConnectionStringPooled, [("Tcms:Integration:Tracker:Fake", "true")]);
            host.Start();
        }

        [OneTimeTearDown]
        public async Task StopTheHost()
        {
            if (host is not null)
            {
                await host.DisposeAsync();
            }
        }

        [SetUp]
        public async Task BindAndConnect() => World = await new TrackerIssueSeeder(Seed, Host).SeedAsync(Cancellation);
    }

    /// <summary>The three availability states of a read.</summary>
    [TestFixture]
    public sealed class Availability : TrackerIssueFixture
    {
        [Test]
        public async Task Should_AnswerTheLiveIssue_When_TheViewerIsEntitled()
        {
            var answer = await IntegrationBinding.LookupAsync(
                Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.That(answer.Reading, Is.EqualTo(Reading.Allowed));
            Assert.Multiple(() =>
            {
                Assert.That(answer.Value!.State, Is.EqualTo(TrackerIssueAvailability.AVAILABLE));
                Assert.That(answer.Value!.Issue?.Title, Is.EqualTo("Fix the rounding"));
                Assert.That(answer.Value!.Issue?.Key, Is.EqualTo("PAY-991"), "fetched, never stored: a key moves");
            });
        }

        [Test]
        public async Task Should_AnswerNotConnected_When_TheViewerNeverConnected()
        {
            var looked = await IntegrationBinding.LookupAsync(
                Host, World.AsCarla, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);
            var searched = await IntegrationBinding.SearchAsync(Host, World.AsCarla, World.Project, "rounding", null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(looked.Value?.State, Is.EqualTo(TrackerIssueAvailability.NOT_CONNECTED));
                Assert.That(searched.Value?.State, Is.EqualTo(TrackerIssueAvailability.NOT_CONNECTED));
            });
        }

        [Test]
        public async Task Should_AnswerUnavailableWithNoIssue_When_TheViewerCannotSeeIt()
        {
            var answer = await IntegrationBinding.LookupAsync(
                Host, World.AsBob, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(answer.Value?.State, Is.EqualTo(TrackerIssueAvailability.UNAVAILABLE));
                Assert.That(answer.Value?.Issue, Is.Null, "no title, key or status, or the preview is an oracle");
            });
        }

        [Test]
        public async Task Should_AnswerUnavailable_When_TheTrackerIsDown()
        {
            IntegrationBinding.BreakHost(Host, TrackerInputs.Jira, "connection reset");

            var answer = await IntegrationBinding.LookupAsync(
                Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.That(answer.Value?.State, Is.EqualTo(TrackerIssueAvailability.UNAVAILABLE), "an outage reads as a refusal does");
        }

        [Test]
        public async Task Should_AnswerUnavailableRatherThanNotFound_When_TheProjectHasNoBinding()
        {
            var deleted = await IntegrationBinding.DeleteBindingAsync(Host, World.AsLead, World.Project, World.Binding, Cancellation);

            var answer = await IntegrationBinding.LookupAsync(
                Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(deleted.Outcome, Is.EqualTo(Answered.Deleted));
                Assert.That(answer.Reading, Is.EqualTo(Reading.Allowed), "the page renders and the panel says the tracker is not set up");
                Assert.That(answer.Value?.State, Is.EqualTo(TrackerIssueAvailability.UNAVAILABLE));
            });
        }
    }

    /// <summary>The per-user boundary, through the service and its cache.</summary>
    [TestFixture]
    public sealed class TheLeak : TrackerIssueFixture
    {
        [Test]
        public async Task Should_GiveBobNothing_When_AliceHasJustReadTheTitle()
        {
            var forAlice = await IntegrationBinding.LookupAsync(
                Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);
            var forBob = await IntegrationBinding.LookupAsync(
                Host, World.AsBob, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(forAlice.Value?.Issue?.Title, Is.EqualTo("Fix the rounding"));
                Assert.That(
                    forBob.Value?.State,
                    Is.EqualTo(TrackerIssueAvailability.UNAVAILABLE),
                    "AVAILABLE means the cache is keyed by binding and Bob reads Alice's copy");
                Assert.That(forBob.Value?.Issue, Is.Null);
            });
        }

        [Test]
        public async Task Should_NotReachTheTracker_When_OnePersonReadsASecondTime()
        {
            var first = await IntegrationBinding.LookupAsync(
                Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);
            var afterFirst = IntegrationBinding.TrackerCalls(Host);

            await IntegrationBinding.LookupAsync(Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.Value?.State, Is.EqualTo(TrackerIssueAvailability.AVAILABLE));
                Assert.That(IntegrationBinding.TrackerCalls(Host), Is.EqualTo(afterFirst), "or the isolation above is bought by not caching");
            });
        }

        [Test]
        public async Task Should_ForgetThatPersonsAnswers_When_TheyRotateTheirCredential()
        {
            await IntegrationBinding.LookupAsync(Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);
            var before = IntegrationBinding.TrackerCalls(Host);

            var rotated = await IntegrationBinding.ConnectAsync(
                Host, World.AsAlice, TrackerInputs.Connection($"token-for-{World.AliceAccount}", accountId: World.AliceAccount), Cancellation);
            await IntegrationBinding.LookupAsync(Host, World.AsAlice, World.Project, TrackerIssueWorld.IssueId, null, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(rotated.Outcome, Is.EqualTo(Answered.Connected));
                Assert.That(IntegrationBinding.TrackerCalls(Host), Is.GreaterThan(before), "a forgotten token must not keep previewing");
            });
        }
    }

    /// <summary>Filing, as the caller, once per key.</summary>
    [TestFixture]
    public sealed class Filing : TrackerIssueFixture
    {
        private static readonly TrackerIssueCreateInput Draft = new(null, "body", null, "Rounding is wrong on the summary");

        [Test]
        public async Task Should_AnswerTheIssueAlreadyFiled_When_TheKeyIsReplayed()
        {
            var first = await IntegrationBinding.FileAsync(Host, World.AsAlice, World.Project, Draft, "key-1", Cancellation);
            var afterFirst = IntegrationBinding.TrackerCalls(Host);

            var again = await IntegrationBinding.FileAsync(Host, World.AsAlice, World.Project, Draft, "key-1", Cancellation);

            Assert.That(again.Outcome, Is.EqualTo(Answered.Filed));
            Assert.Multiple(() =>
            {
                Assert.That(first.Created, Is.True);
                Assert.That(again.Created, Is.False, "200, not 201: a duplicate is a second issue in somebody else's tracker");
                Assert.That(again.View.Id, Is.EqualTo(first.View.Id));
                Assert.That(IntegrationBinding.TrackerCalls(Host), Is.EqualTo(afterFirst));
            });
        }

        [Test]
        public async Task Should_AnswerNotConnected_When_TheCallerNeverConnected()
        {
            var outcome = await IntegrationBinding.FileAsync(Host, World.AsCarla, World.Project, Draft, null, Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.NotConnected), "a create cannot answer 'unavailable': nothing happened");
        }

        [Test]
        public async Task Should_AnswerUnavailableAndRecordAFailedAttempt_When_TheTrackerRefuses()
        {
            IntegrationBinding.BreakHost(Host, TrackerInputs.Jira, "502 from the gateway");

            var outcome = await IntegrationBinding.FileAsync(Host, World.AsAlice, World.Project, Draft, null, Cancellation);

            await using var session = await SqlSession.AppInCompanyAsync(Connections, World.Company, Cancellation);
            var statuses = await session.StringsAsync("SELECT status FROM tracker_issue_creation", Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(outcome.Outcome, Is.EqualTo(Answered.Unavailable));
                Assert.That(statuses, Is.EqualTo(new[] { "FAILED" }), "written PENDING before the call and completed after");
            });
        }

        [Test]
        public async Task Should_MarkTheCallersConnection_When_TheTrackerRefusesTheirToken()
        {
            IntegrationBinding.BreakHost(Host, TrackerInputs.Jira, "401 Unauthorized");

            await IntegrationBinding.FileAsync(Host, World.AsAlice, World.Project, Draft, null, Cancellation);
            var own = await IntegrationBinding.ListIdentitiesAsync(Host, World.AsAlice, Cancellation);

            Assert.That(own, Has.Count.EqualTo(1));
            Assert.That(own[0].LastError, Is.Not.Null, "a dead token is noticed without anybody pressing Test");
        }

        [Test]
        public async Task Should_RecordTheBackstopEventWithTheProvider_When_TheIssueIsFiled()
        {
            var outcome = await IntegrationBinding.FileAsync(Host, World.AsAlice, World.Project, Draft, null, Cancellation);

            var rows = await new OutboxProbe(Connections).RowsAsync(World.Company, Cancellation);
            var payloads = rows.Where(row => row.EventType == OutboxEvents.TrackerIssueCreated)
                .Select(row => row.Payload.Replace(" ", string.Empty, StringComparison.Ordinal))
                .ToList();
            Assert.Multiple(() =>
            {
                Assert.That(outcome.Outcome, Is.EqualTo(Answered.Filed));
                Assert.That(payloads, Has.Count.EqualTo(1));
                Assert.That(payloads, Is.All.Contains("\"provider\":\"JIRA_CLOUD\""), "the handler's row and the client's must agree");
            });
        }

        [Test]
        public async Task Should_AnswerNotConnected_When_AHolderOfTheKeyHasNoConnection()
        {
            var outcome = await IntegrationBinding.FileAsync(Host, World.AsLead, World.Project, Draft, null, Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.NotConnected), "the gate is passed before the connection is looked for");
        }

        [Test]
        public async Task Should_AnswerNotFound_When_TheProjectCannotBeReached()
        {
            var outcome = await IntegrationBinding.FileAsync(Host, World.AsAlice, Ids.NewId(), Draft, null, Cancellation);

            Assert.That(outcome.Outcome, Is.EqualTo(Answered.NotFound), "404, never 403: no existence oracle");
        }
    }
}
