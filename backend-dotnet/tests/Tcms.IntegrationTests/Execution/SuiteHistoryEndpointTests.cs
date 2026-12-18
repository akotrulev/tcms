using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>GET /projects/{projectId}/suites/{suiteId}/history</c> — one suite's pass rate, run by run. Ported from
/// <c>backend/src/test/java/com/tcms/execution/SuiteHistoryEndpointTest.java</c>, one nested fixture per Java nested class, under the
/// Java name.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: only the filed arm of a suite's membership counted; rows nobody recorded dropped instead of
/// counted <c>notRun</c>; a run with nothing recorded vanishing; today's suite version stamped on an old run; and a withdrawn run's
/// entry vanishing.</para>
/// <para>Differs from the Java class: each test seeds two fresh companies, and the loops over entries are sequence assertions.</para>
/// </remarks>
public static class SuiteHistoryEndpointTests
{
    /// <summary>A suite's history is its resolved membership, and nothing else.</summary>
    public sealed class Membership : RecordedSuiteHistoryFixture
    {
        [Test]
        public async Task Should_CountTheFiledAndTheClaimedCases_When_ASuiteClaimsFromAnother()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            var entry = history.Entries.Single(run => run.RunName == "Nightly 1");
            Assert.Multiple(() =>
            {
                Assert.That(entry.Counts.Total, Is.EqualTo(2), "its own case and the claimed one, not Login's");
                Assert.That(entry.Counts.Passed, Is.EqualTo(2), "passed");
                Assert.That(entry.Counts.Failed, Is.Zero, "Login failed in this run");
            });
        }

        [Test]
        public async Task Should_CoverOnlyItself_When_AnotherSuiteClaimsItsCase()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Refunds, HttpStatusCode.OK, Cancellation);

            Assert.That(history.Entries.Single(run => run.RunName == "Nightly 1").Counts.Total, Is.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer200WithNoEntries_When_TheSuiteHoldsNoCase()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Empty, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(history.Entries, Is.Empty, "entries");
                Assert.That(history.VersionMarkers, Has.Count.EqualTo(1), "created through POST /suites, so it has a v1");
            });
        }
    }

    /// <summary>An unrecorded row is coverage here, and not history on the case timeline.</summary>
    public sealed class Counts : RecordedSuiteHistoryFixture
    {
        [Test]
        public async Task Should_CountAnUnrecordedRowAsNotRun_When_TheRunCoveredTheCase()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            var counts = history.Entries.Single(run => run.RunName == "Nightly 2").Counts;
            Assert.Multiple(() =>
            {
                Assert.That(counts.Total, Is.EqualTo(2), "total");
                Assert.That(counts.Failed, Is.EqualTo(1), "failed");
                Assert.That(counts.NotRun, Is.EqualTo(1), "Refunds' case was materialised and never recorded");
            });
        }

        [Test]
        public async Task Should_AddTheBucketsUpToTheTotal_When_AnyEntryIsRead()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(history.Entries, Has.Count.EqualTo(5), "entries");
                Assert.That(
                    history.Entries.Select(entry => CountVector.Buckets(entry.Counts)),
                    Is.EqualTo(history.Entries.Select(entry => entry.Counts.Total)));
            });
        }

        [Test]
        public async Task Should_KeepAnEntryTimedByTheRun_When_TheRunRecordedNothing()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            var entry = history.Entries.Single(run => run.RunName == "Opened, not started");
            Assert.Multiple(() =>
            {
                Assert.That(entry.Counts.NotRun, Is.EqualTo(2), "notRun");
                Assert.That(entry.Counts.Passed, Is.Zero, "passed");
                Assert.That(entry.ExecutedAt, Is.Not.EqualTo(default(DateTimeOffset)), "the run's start stands in");
            });
        }
    }

    /// <summary>The composition at the time of the run, not the one in force now.</summary>
    public sealed class Versions : RecordedSuiteHistoryFixture
    {
        [TestCase("Nightly 1", 3)]
        [TestCase("Nightly 2", 3)]
        [TestCase("Nightly 3", 4)]
        public async Task Should_StampTheVersionInForce_When_TheCompositionChangedBetweenRuns(string run, int versionNo)
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            Assert.That(history.Entries.Single(entry => entry.RunName == run).SuiteVersionNo, Is.EqualTo(versionNo));
        }

        [Test]
        public async Task Should_MarkEveryCompositionOldestFirstWithoutAComment_When_HistoryIsRead()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            // Create, its own case filed, Refunds' case claimed, and the case filed 36 hours ago.
            Assert.That(history.VersionMarkers.Select(marker => marker.VersionNo), Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.Multiple(() =>
            {
                Assert.That(history.VersionMarkers.Select(marker => marker.ChangeComment), Is.All.Null, "no author's note");
                Assert.That(history.VersionMarkers[0].Author?.DisplayName, Is.EqualTo("L. Lead of Acme"), "the company's name for them");
            });
        }

        [Test]
        public async Task Should_ReportOneVersionEverywhere_When_TheCompositionStoppedChanging()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Refunds, HttpStatusCode.OK, Cancellation);

            Assert.That(history.Entries.Select(entry => entry.SuiteVersionNo), Is.EqualTo(new[] { 2, 2, 2, 2, 2 }));
        }
    }

    /// <summary>A withdrawn run's entry survives it, and says so.</summary>
    public sealed class WithdrawnRuns : RecordedSuiteHistoryFixture
    {
        [TestCase("Withdrawn run", true)]
        [TestCase("Nightly 1", false)]
        public async Task Should_MarkOnlyTheWithdrawnRunsEntry_When_HistoryIsRead(string run, bool deleted)
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Refunds, HttpStatusCode.OK, Cancellation);

            Assert.That(history.Entries.Single(entry => entry.RunName == run).RunDeleted, Is.EqualTo(deleted));
        }
    }

    /// <summary>The states a real installation is in.</summary>
    public sealed class OrdinaryStates : RecordedSuiteHistoryFixture
    {
        [Test]
        public async Task Should_HaveOneEntryForEveryRunThatCoveredIt_When_TheSuiteClaimsFromAnother()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            Assert.That(
                history.Entries.Select(entry => entry.RunName),
                Is.EquivalentTo(new[] { "Nightly 1", "Nightly 2", "Nightly 3", "Opened, not started", "Withdrawn run" }));
        }

        [Test]
        public async Task Should_LeaveOutARun_When_ItNeverTouchedTheSuite()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Login, HttpStatusCode.OK, Cancellation);

            Assert.That(
                history.Entries.Select(entry => entry.RunName),
                Is.EquivalentTo(new[] { "Nightly 1", "Nightly 2", "Nightly 3", "Opened, not started" }));
        }

        [Test]
        public async Task Should_ListEntriesOldestFirst_When_HistoryIsRead()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(history.Entries, Has.Count.EqualTo(5), "entries");
                Assert.That(history.Entries.Select(entry => entry.ExecutedAt), Is.Ordered, "oldest first");
            });
        }

        [Test]
        public async Task Should_NameItsRunConfigurationAndRelease_When_AnEntryIsRead()
        {
            var history = await Api.Suites(Lead).HistoryAsync(People.Banking, Suites.Payments, HttpStatusCode.OK, Cancellation);

            var entry = history.Entries.Single(run => run.RunName == "Nightly 3");
            Assert.Multiple(() =>
            {
                Assert.That(entry.RunKey, Does.StartWith("TR-"), "runKey");
                Assert.That(entry.Configuration, Is.EqualTo("Default"), "configuration");
                Assert.That(entry.ReleaseVersion, Is.EqualTo("4.3"), "releaseVersion");
                Assert.That(entry.RunId, Is.EqualTo(Runs["Nightly 3"]), "runId");
            });
        }
    }

    /// <summary>The two gates answer <c>404</c>, never <c>403</c>. No run is recorded: only the path is at issue.</summary>
    public sealed class Gates : SuiteHistoryFixture
    {
        [Test]
        public async Task Should_Answer404_When_TheSuiteBelongsToASiblingProject()
        {
            var response = await Api.Suites(Lead).HistoryRawAsync(People.Banking, Suites.Mobile, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheMemberHoldsNoGrant()
        {
            var response = await Api.Suites(NoGrant).HistoryRawAsync(People.Banking, Suites.Payments, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheCallerIsAnotherCompanys()
        {
            var response = await Api.Suites(Outsider).HistoryRawAsync(People.Banking, Suites.Payments, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheSuiteDoesNotExist()
        {
            var response = await Api.Suites(Lead).HistoryRawAsync(People.Banking, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_HistoryIsReadWithoutAToken()
        {
            var response = await Api.Suites(string.Empty).HistoryRawAsync(People.Banking, Suites.Payments, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        }

        [Test]
        public async Task Should_IgnoreAVersionFilter_When_TheContractDeclaresNone()
        {
            var filtered = await Api.Suites(Lead)
                .HistoryRawAsync(People.Banking, Suites.Payments, Cancellation, ("versionNo", "1"));
            var unfiltered = await Api.Suites(Lead).HistoryRawAsync(People.Banking, Suites.Payments, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(filtered.StatusCode, Is.EqualTo(HttpStatusCode.OK), filtered.Content);
                Assert.That(unfiltered.StatusCode, Is.EqualTo(HttpStatusCode.OK), unfiltered.Content);
                Assert.That(filtered.Content, Is.EqualTo(unfiltered.Content));
            });
        }
    }
}
