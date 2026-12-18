using System.Net;
using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>GET /projects/{projectId}/cases/{caseId}/history</c> — the case timeline, and what the pin makes readable. Ported from
/// <c>backend/src/test/java/com/tcms/execution/CaseHistoryEndpointTest.java</c>, one nested fixture per Java nested class, under the
/// Java name.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: the <c>scope</c> parameter silently dropped; flakiness counting alternation across a version or
/// a configuration boundary; "first failed" dating the earliest failure ever and not the current streak; a withdrawn run's entry
/// vanishing; and an unrecorded execution row counted as an execution.</para>
/// <para>Differs from the Java class: each test seeds two fresh companies, and the loops over entries are sequence assertions.</para>
/// </remarks>
public static class CaseHistoryEndpointTests
{
    private const string AllVersions = "ALL_VERSIONS";

    private const string CurrentVersion = "CURRENT_VERSION";

    /// <summary>The parameter the SPA has always sent.</summary>
    public sealed class ScopeParameter : RecordedCaseHistoryFixture
    {
        [Test]
        public async Task Should_CoverOneVersionOrTheWholeLife_When_TheScopeDiffers()
        {
            var current = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", CurrentVersion));
            var all = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.Multiple(() =>
            {
                Assert.That(current.Summary.Executions, Is.EqualTo(3), "v2 was executed by R4, R5 and R6");
                Assert.That(all.Summary.Executions, Is.EqualTo(6), "six executions across both versions");
                Assert.That(current.Entries, Has.Count.EqualTo(3), "current entries");
                Assert.That(all.Entries, Has.Count.EqualTo(6), "all entries");
            });
        }

        [Test]
        public async Task Should_AnswerAsCurrentVersion_When_NoScopeIsNamed()
        {
            var byDefault = await Api.Cases(Lead).HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation);
            var named = await Api.Cases(Lead)
                .HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation, ("scope", CurrentVersion));

            Assert.Multiple(() =>
            {
                Assert.That(byDefault.StatusCode, Is.EqualTo(HttpStatusCode.OK), byDefault.Content);
                Assert.That(named.StatusCode, Is.EqualTo(HttpStatusCode.OK), named.Content);
                Assert.That(byDefault.Content, Is.EqualTo(named.Content), "blending versions by default would mislead");
            });
        }

        [TestCase(CurrentVersion, "Current version (v2)")]
        [TestCase(AllVersions, "All versions")]
        public async Task Should_StateItsScope_When_HistoryIsRead(string scope, string sentence)
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", scope));

            Assert.That(history.Summary.Scope, Is.EqualTo(sentence));
        }

        [Test]
        public async Task Should_ServeOnlyTheCurrentVersionsEntries_When_TheScopeIsCurrentVersion()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", CurrentVersion));

            Assert.That(history.Entries.Select(entry => entry.CaseVersionNo), Is.EqualTo(new[] { 2, 2, 2 }));
        }

        [Test]
        public async Task Should_PinTheVersion_When_CaseVersionNoIsSentBesideAScope()
        {
            var history = await Api.Cases(Lead).HistoryAsync(
                People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions), ("caseVersionNo", "1"));

            Assert.That(history.Entries.Select(entry => entry.CaseVersionNo), Is.EqualTo(new[] { 1, 1, 1 }));
        }

        [Test]
        public async Task Should_Answer400NamingTheTwoScopes_When_TheScopeIsUnknown()
        {
            var response = await Api.Cases(Lead)
                .HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation, ("scope", "EVERYTHING"));

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
                Assert.That(response.Content, Does.Contain(CurrentVersion));
                Assert.That(response.Content, Does.Contain(AllVersions));
                Assert.That(response.Content, Does.Not.Contain("CaseHistoryService"), "the type name is internal");
            });
        }
    }

    /// <summary>"Green, green, edited to v2, red, red".</summary>
    public sealed class Markers : RecordedCaseHistoryFixture
    {
        [Test]
        public async Task Should_CarryBothVersionsOldestFirst_When_TheScopeIsAllVersions()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.VersionMarkers.Select(marker => marker.VersionNo), Is.EqualTo(new[] { 1, 2 }));
            Assert.Multiple(() =>
            {
                Assert.That(history.VersionMarkers[1].ChangeComment, Is.EqualTo("Cover tax"), "changeComment");
                Assert.That(history.VersionMarkers[1].Author?.DisplayName, Is.EqualTo("L. Lead of Acme"), "the company's name for them");
            });
        }

        [Test]
        public async Task Should_KeepOnlyTheScopedVersionsMarker_When_TheScopeIsCurrentVersion()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", CurrentVersion));

            Assert.That(history.VersionMarkers.Select(marker => marker.VersionNo), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public async Task Should_PlaceTheEditBetweenTheTwoVersionsResults_When_TheScopeIsAllVersions()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            var edited = history.VersionMarkers[1].OccurredAt;
            Assert.That(
                history.Entries.Select(entry => (entry.CaseVersionNo, After: entry.ExecutedAt > edited)),
                Is.EqualTo(new[] { (2, true), (2, true), (2, true), (1, false), (1, false), (1, false) }),
                $"newest first, each on its own side of the edit at {edited:O}");
        }
    }

    /// <summary>Flakiness and first-failed, the two figures that are easy to get plausibly wrong.</summary>
    public sealed class DerivedInsight : RecordedCaseHistoryFixture
    {
        [Test]
        public async Task Should_CountAlternationWithinOneVersionAndConfiguration_When_FlakinessIsScored()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            // One transition over three pairs: naive alternation gives 0.4, scoping by version alone 0.25.
            Assert.That(history.Summary.FlakinessScore, Is.EqualTo(1.0 / 3.0).Within(1e-9));
        }

        [Test]
        public async Task Should_HaveNoFlakiness_When_NothingCouldHaveAlternated()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseB, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.Summary.FlakinessScore, Is.Null, "0.0 would say a case run once is stable");
        }

        [Test]
        public async Task Should_DateTheCurrentStreak_When_TheCaseIsFailing()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.Multiple(() =>
            {
                Assert.That(
                    history.Summary.FirstFailedAt,
                    Is.EqualTo(TargetNow.AddDays(-2)).Within(TimeSpan.FromHours(2)),
                    "the streak starts two days ago; the failures before the fix are repaired");
                Assert.That(history.Summary.FirstFailedInRelease, Is.EqualTo("4.3"), "the release in force then");
            });
        }

        [Test]
        public async Task Should_HaveNoFirstFailed_When_TheLatestResultIsGreen()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseB, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.Summary.FirstFailedAt, Is.Null);
        }
    }

    /// <summary>A withdrawn run's entry survives it, and says so.</summary>
    public sealed class WithdrawnRuns : RecordedCaseHistoryFixture
    {
        [Test]
        public async Task Should_KeepAndMarkTheEntry_When_ItsRunWasWithdrawn()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseB, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.Entries.Select(entry => entry.RunDeleted), Is.EqualTo(new[] { true }));
        }

        [Test]
        public async Task Should_NotMarkAnEntry_When_ItsRunIsLive()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.Entries.Select(entry => entry.RunDeleted), Is.EqualTo(new[] { false, false, false, false, false, false }));
        }
    }

    /// <summary>The states a real installation is in.</summary>
    public sealed class OrdinaryStates : RecordedCaseHistoryFixture
    {
        [Test]
        public async Task Should_Answer200WithZeros_When_TheCaseWasNeverExecuted()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseC, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.Multiple(() =>
            {
                Assert.That(history.Entries, Is.Empty, "entries");
                Assert.That(history.Summary.Executions, Is.Zero, "executions");
                Assert.That(history.Summary.Passed, Is.Zero, "passed");
                Assert.That(history.Summary.LastExecutedAt, Is.Null, "lastExecutedAt");
                Assert.That(history.Summary.FlakinessScore, Is.Null, "flakinessScore");
                Assert.That(history.VersionMarkers, Has.Count.EqualTo(1), "a case authored through POST has its v1");
            });
        }

        [Test]
        public async Task Should_NotCountAnUnrecordedRow_When_ARunWasOpenedAndLeftAlone()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.That(history.Summary.Executions, Is.EqualTo(6));
        }

        [Test]
        public async Task Should_CountPassedAndFailedAcrossBothVersions_When_TheScopeIsAllVersions()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.Multiple(() =>
            {
                Assert.That(history.Summary.Passed, Is.EqualTo(2), "passed");
                Assert.That(history.Summary.Failed, Is.EqualTo(4), "failed");
                Assert.That(history.Summary.CurrentVersionNo, Is.EqualTo(2), "currentVersionNo");
            });
        }

        [Test]
        public async Task Should_NameItsRunConfigurationAndRecorder_When_AnEntryIsRead()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", CurrentVersion));

            var newest = history.Entries[0];
            Assert.Multiple(() =>
            {
                Assert.That(newest.RunName, Is.EqualTo("Nightly 5"), "runName");
                Assert.That(newest.StatusKind, Is.EqualTo(StatusKind.FAILED), "statusKind");
                Assert.That(newest.StatusName, Is.EqualTo("Failed"), "the project's own word");
                Assert.That(newest.StatusColor, Is.Not.Empty, "statusColor");
                Assert.That(newest.Configuration, Is.EqualTo("Default"), "configuration");
                Assert.That(newest.ExecutedBy?.DisplayName, Is.EqualTo("E. Engineer"), "executedBy");
                Assert.That(newest.Source, Is.EqualTo(ExecutionHistoryEntrySource.MANUAL), "source");
                Assert.That(newest.EvidenceCount, Is.Zero, "evidenceCount");
                Assert.That(newest.Defects, Is.Empty, "defects");
            });
        }

        [Test]
        public async Task Should_ListEntriesNewestFirst_When_HistoryIsRead()
        {
            var history = await Api.Cases(Lead)
                .HistoryAsync(People.Banking, Cases.CaseA, HttpStatusCode.OK, Cancellation, ("scope", AllVersions));

            Assert.Multiple(() =>
            {
                Assert.That(history.Entries, Has.Count.EqualTo(6), "entries");
                Assert.That(history.Entries.Select(entry => entry.ExecutedAt), Is.Ordered.Descending, "newest first");
            });
        }
    }

    /// <summary>The two gates answer <c>404</c>, never <c>403</c>. No run is recorded: only the path is at issue.</summary>
    public sealed class Gates : CaseHistoryFixture
    {
        [Test]
        public async Task Should_Answer404_When_TheCaseBelongsToASiblingProject()
        {
            var response = await Api.Cases(Lead).HistoryRawAsync(People.Banking, Cases.MobileCase, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheMemberHoldsNoGrant()
        {
            var response = await Api.Cases(NoGrant).HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheCallerIsAnotherCompanys()
        {
            var response = await Api.Cases(Outsider).HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheCaseDoesNotExist()
        {
            var response = await Api.Cases(Lead).HistoryRawAsync(People.Banking, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_HistoryIsReadWithoutAToken()
        {
            var response = await Api.Cases(string.Empty).HistoryRawAsync(People.Banking, Cases.CaseA, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), response.Content);
        }
    }
}
