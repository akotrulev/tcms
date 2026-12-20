using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// <c>POST /projects/{projectId}/ingestions</c> and the mapping endpoint that makes its unmatched list actionable. Ported from
/// <c>backend/src/test/java/com/tcms/execution/IngestionEndpointTest.java</c>, one nested fixture per Java nested class (its
/// <c>Run</c> is <see cref="TheRun"/>; its two top-level tests are <see cref="Collapsing"/>). The history, upload and attribution
/// halves are in the other parts of this class.
/// </summary>
/// <remarks>
/// <para>What the Java class caught: each rung of the matching ladder alone; a parse inside the wrong transaction, which would make
/// every retry ingest twice; a report matching nothing opening an empty run; a CI token able to re-point where results land; and a
/// run not marked <c>INGESTED</c>.</para>
/// <para>Differs from the Java class: each test seeds a fresh company instead of clearing tables; the CI job posts with its API
/// token, where the Java used a session for the same account outside its attribution tests; and the 1 MiB report cap and an
/// anonymous <c>401</c> per operation are added.</para>
/// </remarks>
public static partial class IngestionEndpointTests
{
    /// <summary>The four-step ladder, each rung exercised on its own.</summary>
    public sealed class Ladder : IngestionFixture
    {
        [Test]
        public async Task Should_MatchByAutomationKey_When_TheTestNameIsTheKey()
        {
            var job = await PostedAsync(KeyedPass(), "ik-1");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Keyed.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(job.MatchedCount, Is.EqualTo(1), "matched");
                Assert.That(job.UnmatchedCount, Is.Zero, "unmatched");
                Assert.That(execution.Select(row => row.StatusKind), Is.EqualTo(new[] { "PASSED" }), "the keyed case's verdict");
            });
        }

        [Test]
        public async Task Should_MatchByDisplayKey_When_TheTestNameEmbedsIt()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.PartialTest", $"rounds [{World.Annotated.Key}]", "expected 3 but was 4"));

            var job = await PostedAsync(report, "ik-2");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Annotated.Id, Cancellation);
            Assert.That(execution, Has.Count.EqualTo(1), "the annotated case's execution");
            Assert.Multiple(() =>
            {
                Assert.That(job.MatchedCount, Is.EqualTo(1), "matched");
                Assert.That(execution[0].StatusKind, Is.EqualTo("FAILED"), "verdict");
                Assert.That(execution[0].Comment, Does.Contain("expected 3 but was 4"), "comment");
            });
        }

        [Test]
        public async Task Should_MatchByTheConfirmedMapping_When_NoKeyNamesTheCase()
        {
            await ConfirmedAsync("com.acme.IdemTest#IS  Idempotent", World.Mapped.Id);

            var job = await PostedAsync(
                JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.IdemTest", "is idempotent")), "ik-3");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Mapped.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(job.MatchedCount, Is.EqualTo(1), "matched");
                Assert.That(execution.Select(row => row.StatusKind), Is.EqualTo(new[] { "PASSED" }), "the mapped case's verdict");
            });
        }

        [Test]
        public async Task Should_CountAndNameTheTest_When_NothingAnswersToIt()
        {
            var job = await PostedAsync(
                JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.GhostTest", "nobody has ever seen this")), "ik-4");

            Assert.That(job.Unmatched, Has.Count.EqualTo(1), "unmatched names");
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(job.MatchedCount, Is.Zero, "matched");
                Assert.That(job.UnmatchedCount, Is.EqualTo(1), "unmatched");
                Assert.That(job.Unmatched[0].Name, Is.EqualTo("com.acme.GhostTest#nobody has ever seen this"), "name");
                Assert.That(
                    job.Unmatched[0].NormalizedName, Is.EqualTo("com.acme.ghosttest#nobody has ever seen this"), "normalizedName");
                Assert.That(await IngestionRows.LiveCaseCountAsync(World.Company, Cancellation), Is.EqualTo(4), "no case stub was created");
            });
        }

        [Test]
        public async Task Should_OpenNoRun_When_NothingMatched()
        {
            var response = await PostAsync(Unmatchable(), "ik-5");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Contain("runId"), "served as null");
                Assert.That(await IngestionRows.RunsAsync(World.Company, Cancellation), Is.Empty, "no run of zero cases");
            });
        }

        [Test]
        public async Task Should_RecordTheReportedDuration_When_TheReportCarriesOne()
        {
            await PostedAsync(KeyedPass(), "ik-duration");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Keyed.Id, Cancellation);
            Assert.That(execution.Select(row => row.DurationMs), Is.EqualTo(new long?[] { 100 }), "time=\"0.1\" is 100 ms");
        }

        [Test]
        public async Task Should_MaterialiseOnlyTheMatchedCase_When_AnotherTestIsUnmatched()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"),
                JUnitReportBuilder.Case("com.acme.GhostTest", "unknown"));

            await PostedAsync(report, "ik-6");

            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await IngestionRows.ExecutionCountAsync(World.Company, Cancellation), Is.EqualTo(1), "executions");
                Assert.That(
                    await IngestionRows.ExecutionsOfAsync(World.Company, World.Stranger.Id, Cancellation), Is.Empty, "the stranger case");
            });
        }
    }

    /// <summary>The run the results land in.</summary>
    public sealed class TheRun : IngestionFixture
    {
        [Test]
        public async Task Should_OpenAnIngestedStartedRun_When_AReportMatches()
        {
            await PostedAsync(KeyedPass(), "ik-7");

            var runs = await IngestionRows.RunsAsync(World.Company, Cancellation);
            Assert.That(runs, Has.Count.EqualTo(1), "runs");
            Assert.Multiple(() =>
            {
                Assert.That(runs[0].Source, Is.EqualTo("INGESTED"), "source");
                Assert.That(runs[0].Status, Is.EqualTo("IN_PROGRESS"), "status");
            });
        }

        [Test]
        public async Task Should_Answer409AndRecordNoJob_When_TheNamedRunIsClosed()
        {
            var first = await PostedAsync(KeyedPass(), "ik-8");
            await Seed.RunCompletedAsync(World.Company, first.RunId!.Value, Cancellation);

            var refused = await Ci.IngestRawAsync(World.Banking, IngestionBodies.Junit(KeyedPass(), first.RunId), "ik-9", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), refused.Content);
            Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404_When_TheNamedRunIsNoRunOfTheProject()
        {
            var refused = await Ci.IngestRawAsync(World.Banking, IngestionBodies.Junit(KeyedPass(), Ids.NewId()), "ik-10", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
        }

        [Test]
        public async Task Should_PutTheCommitAndBranchOnTheRun_When_TheJobSendsThem()
        {
            var body = IngestionBodies.Junit(KeyedPass()).With("commitSha", "4f9c2b1e8a7d").With("branch", "main");

            await Ci.IngestAsync(World.Banking, body, "ik-git", HttpStatusCode.Created, Cancellation);

            var runs = await IngestionRows.RunsAsync(World.Company, Cancellation);
            Assert.That(runs, Has.Count.EqualTo(1), "runs");
            Assert.Multiple(() =>
            {
                Assert.That(runs[0].CommitSha, Is.EqualTo("4f9c2b1e8a7d"), "commit_sha");
                Assert.That(runs[0].Branch, Is.EqualTo("main"), "branch");
            });
        }

        [Test]
        public async Task Should_RefuseTheWholePost_When_TheCommitShaIsMalformed()
        {
            var body = IngestionBodies.Junit(KeyedPass()).With("commitSha", "main");

            var refused = await Ci.IngestRawAsync(World.Banking, body, "ik-bad-sha", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await IngestionRows.RunsAsync(World.Company, Cancellation), Is.Empty, "runs");
                Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Is.Empty, "jobs");
            });
        }

        [Test]
        public async Task Should_IgnoreTheGitFields_When_ThePostNamesAnExistingRun()
        {
            var first = await PostedAsync(KeyedPass(), "ik-11");
            var body = IngestionBodies.Junit(KeyedPass(), first.RunId).With("commitSha", "4f9c2b1e8a7d");

            await Ci.IngestAsync(World.Banking, body, "ik-12", HttpStatusCode.Created, Cancellation);

            var runs = await IngestionRows.RunsAsync(World.Company, Cancellation);
            Assert.That(runs.Select(run => run.CommitSha), Is.EqualTo(new string?[] { null }), "one run, no commit");
        }
    }

    /// <summary>The CI retry.</summary>
    public sealed class Idempotency : IngestionFixture
    {
        [Test]
        public async Task Should_Answer200WithTheOriginalJob_When_TheKeyIsRetried()
        {
            var first = await PostedAsync(KeyedPass(), "ik-same");

            var retry = await PostAsync(KeyedPass(), "ik-same");

            Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.Deserialize<IngestionJob>(retry).Id, Is.EqualTo(first.Id), "the original job");
                Assert.That(ApiClient.Header(retry, "Location"), Is.Null, "a replay creates nothing");
                Assert.That(await IngestionRows.RunsAsync(World.Company, Cancellation), Has.Count.EqualTo(1), "runs");
                Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Has.Count.EqualTo(1), "jobs");
            });
        }

        [Test]
        public async Task Should_Answer400OnTheHeader_When_NoIdempotencyKeyIsSent()
        {
            var refused = await PostAsync(KeyedPass(), null);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.ErrorFields(refused), Does.Contain("Idempotency-Key"));
                Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Is.Empty, "jobs");
            });
        }
    }

    /// <summary><c>result:submit</c> to post, <c>project:contribute</c> to confirm a mapping.</summary>
    public sealed class Gates : IngestionFixture
    {
        [Test]
        public async Task Should_Answer404AndWriteNothing_When_SomebodyOffTheProjectPosts()
        {
            var refused = await Api.Ingestions(NoGrant)
                .IngestRawAsync(World.Banking, IngestionBodies.Junit(KeyedPass()), "ik-11", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Is.Empty, "jobs");
                Assert.That(await IngestionRows.RunsAsync(World.Company, Cancellation), Is.Empty, "runs");
            });
        }

        /// <summary>
        /// The security property of ingestion (roles spec §A6): a leaked CI token that could confirm a mapping could bind every
        /// failing test to a throwaway case and turn a red suite green.
        /// </summary>
        [Test]
        public async Task Should_Answer403_When_TheCiTokenConfirmsAMapping()
        {
            await PostedAsync(KeyedPass(), "ik-12");

            var refused = await Api.AutomationMappings(World.Ci.Secret).ConfirmRawAsync(
                World.Banking, IngestionBodies.Mapping(IngestionSeeder.KeyedAutomationKey, World.Stranger.Id), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "Automation Service must not hold case:edit");
            Assert.That(await IngestionRows.MappingCountAsync(World.Company, Cancellation), Is.Zero);
        }
    }

    /// <summary>A payload is refused before anything but the failure itself is written.</summary>
    public sealed class Refusals : IngestionFixture
    {
        private const string NotXml = "not xml at all <<<";

        private const int ReportCapBytes = 1024 * 1024;

        [Test]
        public async Task Should_Answer400AndRecordAFailedJob_When_TheReportIsMalformed()
        {
            var refused = await PostAsync(NotXml, "ik-13");

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            var jobs = await IngestionRows.JobsAsync(World.Company, Cancellation);
            Assert.That(jobs, Has.Count.EqualTo(1), "jobs");
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(ApiClient.ErrorFields(refused), Does.Contain("report"));
                Assert.That(jobs[0].Status, Is.EqualTo("FAILED"), "status");
                Assert.That(jobs[0].Error, Is.Not.Null.And.Not.Empty, "the parser's sentence is on the row");
                Assert.That(await IngestionRows.RunsAsync(World.Company, Cancellation), Is.Empty, "runs");
            });
        }

        [Test]
        public async Task Should_RecordNothing_When_TheCallerMayNotSubmitTheMalformedReport()
        {
            var refused = await Api.Ingestions(NoGrant)
                .IngestRawAsync(World.Banking, IngestionBodies.Junit(NotXml), "ik-13b", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Is.Empty);
        }

        [Test]
        public async Task Should_Ingest_When_TheCorrectedReportIsRetriedUnderTheSameKey()
        {
            var refused = await PostAsync(NotXml, "ik-14");
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);

            var retried = await PostAsync(KeyedPass(), "ik-14");

            Assert.That(retried.StatusCode, Is.EqualTo(HttpStatusCode.Created), "a FAILED row does not consume its key");
            Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Has.Count.EqualTo(2), "the failure is still there");
        }

        [Test]
        public async Task Should_KeepOneRowPerFailure_When_TwoFailuresShareAKey()
        {
            var first = await PostAsync("not xml <<<", "ik-14b");
            var second = await PostAsync("still not xml <<<", "ik-14b");

            Assert.That(
                new[] { first.StatusCode, second.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.BadRequest, HttpStatusCode.BadRequest }));
            Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Should_Answer400OnFormat_When_NoFormatIsNamed()
        {
            var body = IngestionBodies.Junit(KeyedPass()).With("format", null);

            var refused = await Ci.IngestRawAsync(World.Banking, body, "ik-15", Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("format"));
        }

        [Test]
        public async Task Should_Answer400NamingTheCapAndWriteNothing_When_TheReportIsOneByteOverOneMebibyte()
        {
            var report = JUnitReportBuilder.PaddedTo(KeyedPass(), ReportCapBytes + 1);

            var refused = await PostAsync(report, "ik-big");

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(
                    ApiClient.FieldErrors(refused, "report"),
                    Is.EqualTo(new[] { "That report is larger than the 1024 KB limit. Post it in parts, one run per part." }));
                Assert.That(await IngestionRows.JobsAsync(World.Company, Cancellation), Is.Empty, "jobs");
            });
        }

        [Test]
        public async Task Should_Ingest_When_TheReportIsExactlyOneMebibyte()
        {
            var report = JUnitReportBuilder.PaddedTo(KeyedPass(), ReportCapBytes);

            var job = await PostedAsync(report, "ik-cap");

            Assert.That(job.MatchedCount, Is.EqualTo(1));
        }
    }

    /// <summary>The mapping endpoint: what makes declining auto-created stubs workable.</summary>
    public sealed class Mappings : IngestionFixture
    {
        private const string IdemTest = "com.acme.IdemTest#is idempotent";

        [Test]
        public async Task Should_MoveTheBinding_When_TheNameIsConfirmedAgain()
        {
            await ConfirmedAsync(IdemTest, World.Mapped.Id);
            await ConfirmedAsync(IdemTest, World.Stranger.Id);

            await PostedAsync(JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.IdemTest", "is idempotent")), "ik-16");

            var stranger = await IngestionRows.ExecutionsOfAsync(World.Company, World.Stranger.Id, Cancellation);
            await Assert.MultipleAsync(async () =>
            {
                Assert.That(await IngestionRows.MappingCountAsync(World.Company, Cancellation), Is.EqualTo(1), "mappings");
                Assert.That(stranger.Select(row => row.StatusKind), Is.EqualTo(new[] { "PASSED" }), "the case it moved to");
                Assert.That(
                    await IngestionRows.ExecutionsOfAsync(World.Company, World.Mapped.Id, Cancellation), Is.Empty, "the case it left");
            });
        }

        [Test]
        public async Task Should_Answer400OnCaseId_When_TheCaseIsNotTheProjects()
        {
            var refused = await Api.AutomationMappings(Lead)
                .ConfirmRawAsync(World.Banking, IngestionBodies.Mapping("com.acme.SomeTest#x", Ids.NewId()), Cancellation);

            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
            Assert.That(ApiClient.ErrorFields(refused), Does.Contain("caseId"));
        }

        [Test]
        public async Task Should_ServeTheCaseKeyBesideTheId_When_TheMappingsAreListed()
        {
            await ConfirmedAsync(IdemTest, World.Mapped.Id);

            var listed = await Api.AutomationMappings(Lead).ListAsync(World.Banking, Cancellation);

            Assert.That(listed, Has.Count.EqualTo(1), "mappings");
            Assert.Multiple(() =>
            {
                Assert.That(listed[0].CaseKey, Is.EqualTo(World.Mapped.Key), "caseKey");
                Assert.That(listed[0].TestName, Is.EqualTo("com.acme.idemtest#is idempotent"), "testName");
            });
        }

        [Test]
        public async Task Should_Answer204Twice_When_TheMappingIsDeletedTwice()
        {
            var confirmed = await ConfirmedAsync(IdemTest, World.Mapped.Id);
            var mappings = Api.AutomationMappings(Lead);

            var first = await mappings.DeleteRawAsync(World.Banking, confirmed.Id, Cancellation);
            var second = await mappings.DeleteRawAsync(World.Banking, confirmed.Id, Cancellation);

            Assert.That(
                new[] { first.StatusCode, second.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.NoContent }));
            Assert.That(await IngestionRows.MappingCountAsync(World.Company, Cancellation), Is.Zero);
        }
    }

    /// <summary>Several tests collapsing onto one case.</summary>
    public sealed class Collapsing : IngestionFixture
    {
        [Test]
        public async Task Should_RecordTheWorstOutcome_When_ThreeTestsMatchOneCase()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"),
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull", "expected 3"),
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"));

            var job = await PostedAsync(report, "ik-17");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Keyed.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(execution.Select(row => row.StatusKind), Is.EqualTo(new[] { "FAILED" }), "one execution, the worst verdict");
                Assert.That(job.MatchedCount, Is.EqualTo(3), "matched");
            });
        }

        [Test]
        public async Task Should_WriteOneAuditRow_When_AJobRecordsTwoResults()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"),
                JUnitReportBuilder.Case("com.acme.PartialTest", $"rounds [{World.Annotated.Key}]"));

            await PostedAsync(report, "ik-18");

            Assert.That(await Access.AuditRowsAsync(World.Company, "ingestion.completed", Cancellation), Has.Count.EqualTo(1));
        }
    }
}
