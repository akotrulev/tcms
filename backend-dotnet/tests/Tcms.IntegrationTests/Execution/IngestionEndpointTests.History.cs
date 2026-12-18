using System.Net;
using System.Text;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Execution;

/// <summary>
/// The reads of an ingestion — <c>GET …/ingestions</c>, one job and the verbatim upload — and the columns that record that a
/// credential acted. The Java <c>History</c>, <c>SameInstant</c>, <c>RawReport</c> and <c>Attribution</c> classes, and the
/// anonymous refusals.
/// </summary>
public static partial class IngestionEndpointTests
{
    /// <summary>The history, and the <c>Location</c> that names one job.</summary>
    public sealed class History : IngestionFixture
    {
        [Test]
        public async Task Should_ListNewestFirstWithoutNames_When_TwoReportsWerePosted()
        {
            await PostedAsync(KeyedPass(), "ik-h1");
            await PostedAsync(Unmatchable(), "ik-h2");

            var response = await Api.Ingestions(Lead).ListRawAsync(World.Banking, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var listed = ApiClient.Deserialize<List<IngestionJobSummary>>(response);
            Assert.That(listed, Has.Count.EqualTo(2), "jobs");
            Assert.Multiple(() =>
            {
                Assert.That(listed.Select(job => job.MatchedCount), Is.EqualTo(new[] { 0, 1 }), "newest first");
                Assert.That(listed[0].UnmatchedCount, Is.EqualTo(1), "unmatched");
                Assert.That(listed[0].RunId, Is.Null, "the report that matched nothing opened no run");
                Assert.That(listed[1].RunKey, Does.StartWith("TR-"), "runKey");
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).ItemNames(), Does.Not.Contain("unmatched"), "absent, not an empty array");
            });
        }

        [Test]
        public async Task Should_ResolveTheLocationToTheSameJob_When_AReportIsPosted()
        {
            var posted = await PostAsync(KeyedPass(), "ik-h3");
            Assert.That(posted.StatusCode, Is.EqualTo(HttpStatusCode.Created), posted.Content);
            var location = ApiClient.Header(posted, "Location");
            Assert.That(location, Is.Not.Null, "Location");

            var fetched = await Api.Ingestions(Lead).FollowAsync(location!, Cancellation);

            Assert.That(fetched.Id, Is.EqualTo(ApiClient.Deserialize<IngestionJob>(posted).Id));
        }

        [Test]
        public async Task Should_ServeThePostsOwnUnmatchedList_When_TheJobIsRead()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"),
                JUnitReportBuilder.Case("com.acme.GhostTest", "one that failed", "boom"),
                JUnitReportBuilder.Case("com.acme.GhostTest", "one that passed"));
            var posted = await PostedAsync(report, "ik-h4");

            var read = await Api.Ingestions(Lead).GetAsync(World.Banking, posted.Id, Cancellation);

            Assert.That(read.Unmatched, Has.Count.EqualTo(2), "unmatched");
            Assert.Multiple(() =>
            {
                Assert.That(read.Unmatched, Is.EqualTo(posted.Unmatched), "the post's own list");
                Assert.That(read.Unmatched[0].Outcome, Is.EqualTo(IngestedOutcome.FAILED), "outcome");
                Assert.That(read.Unmatched[0].NormalizedName, Is.EqualTo("com.acme.ghosttest#one that failed"), "normalizedName");
            });
        }

        [Test]
        public async Task Should_CarryTheNamesAgain_When_TheKeyIsRetried()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.GhostTest", "first"),
                JUnitReportBuilder.Case("com.acme.GhostTest", "second"));
            await PostedAsync(report, "ik-h5");

            var retry = await Ci.IngestAsync(World.Banking, IngestionBodies.Junit(report), "ik-h5", HttpStatusCode.OK, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(retry.UnmatchedCount, Is.EqualTo(2), "unmatchedCount");
                Assert.That(retry.Unmatched, Has.Count.EqualTo(2), "unmatched");
            });
        }

        [Test]
        public async Task Should_ServeTheHistory_When_AViewerReadsIt()
        {
            await PostedAsync(KeyedPass(), "ik-h6");

            var listed = await Api.Ingestions(Viewer).ListAsync(World.Banking, Cancellation);

            Assert.That(listed, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404AndListOnlyItsOwn_When_ASiblingProjectHoldsAJob()
        {
            await PostedAsync(KeyedPass(), "ik-h7");
            var elsewhere = await Seed.IngestionJobAsync(World.Company, World.Savings, Ids.NewId(), "elsewhere", null, Cancellation);
            var history = Api.Ingestions(Lead);

            var sibling = await history.GetRawAsync(World.Banking, elsewhere, Cancellation);

            Assert.That(sibling.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), sibling.Content);
            Assert.That(await history.ListAsync(World.Banking, Cancellation), Has.Count.EqualTo(1));
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_TheJobIdIsNothing()
        {
            var missing = await Api.Ingestions(Lead).GetRawAsync(World.Banking, Ids.NewId(), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(ApiClient.Body(missing), Is.Empty, "bodiless");
            });
        }
    }

    /// <summary>
    /// Six jobs sharing one <c>created_at</c>: the only arrangement in which the list's <c>id DESC</c> tiebreak decides anything.
    /// The instant is written by SQL, and the ids are inserted ascending (by their text, which is the order Postgres compares uuids
    /// in), the reverse of what the list must serve.
    /// </summary>
    public sealed class SameInstant : IngestionFixture
    {
        private static readonly DateTimeOffset OneInstant = new DateTimeOffset(2026, 4, 1, 10, 15, 30, TimeSpan.Zero).AddMicroseconds(123456);

        private IReadOnlyList<Guid> ascending = [];

        [SetUp]
        public async Task SeedTheMatrixBuild()
        {
            ascending = Enumerable.Range(0, 6).Select(_ => Ids.NewId()).OrderBy(id => id.ToString("N"), StringComparer.Ordinal).ToList();
            await Task.WhenAll(ascending.Select((id, index) =>
                Seed.IngestionJobAsync(World.Company, World.Banking, id, $"ik-matrix-{index}", OneInstant, Cancellation)));
        }

        [Test]
        public async Task Should_ServeTheNewestIdFirst_When_SixJobsShareAnInstant()
        {
            var listed = await Api.Ingestions(Lead).ListAsync(World.Banking, Cancellation);

            Assert.That(listed.Select(job => job.Id), Is.EqualTo(ascending.Reverse()));
        }

        [Test]
        public async Task Should_ServeTheSameOrderTwice_When_NothingChanged()
        {
            var history = Api.Ingestions(Lead);

            var first = await history.ListAsync(World.Banking, Cancellation);
            var second = await history.ListAsync(World.Banking, Cancellation);

            Assert.That(second.Select(job => job.Id), Is.EqualTo(first.Select(job => job.Id)));
        }
    }

    /// <summary>The verbatim upload: what is served is byte for byte what was posted, never the parsed payload.</summary>
    public sealed class RawReport : IngestionFixture
    {
        [Test]
        public async Task Should_ServeTheExactBytes_When_TheUploadIsDownloaded()
        {
            var report = JUnitReportBuilder.Report(
                JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull"),
                JUnitReportBuilder.Case("com.acme.GhostTest", "unknown"));
            var job = await PostedAsync(report, "ik-r1");

            var fetched = await DownloadAsync(Lead, job.Id);

            Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.OK), fetched.Content);
            Assert.That(fetched.RawBytes, Is.EqualTo(Encoding.UTF8.GetBytes(report)));
        }

        [Test]
        public async Task Should_NameTheDialectInAnInlineFilename_When_AJUnitUploadIsDownloaded()
        {
            var job = await PostedAsync(KeyedPass(), "ik-r2");

            var fetched = await DownloadAsync(Lead, job.Id);

            Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.OK), fetched.Content);
            Assert.Multiple(() =>
            {
                Assert.That(fetched.ContentType, Is.EqualTo("application/xml"), "Content-Type");
                Assert.That(
                    ApiClient.Header(fetched, "Content-Disposition"),
                    Is.EqualTo($"inline; filename=\"ingestion-{job.Id:D}-junit.xml\""));
            });
        }

        [Test]
        public async Task Should_ServeTheUpload_When_AViewerDownloadsIt()
        {
            var job = await PostedAsync(KeyedPass(), "ik-r3");

            var fetched = await DownloadAsync(Viewer, job.Id);

            Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.OK), fetched.Content);
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_TheJobIsASiblingProjects()
        {
            var elsewhere = await Seed.IngestionJobAsync(World.Company, World.Savings, Ids.NewId(), "elsewhere", null, Cancellation);

            var fetched = await DownloadAsync(Lead, elsewhere);

            Assert.Multiple(() =>
            {
                Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(ApiClient.Body(fetched), Is.Empty, "bodiless");
            });
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_TheDownloadedJobIdIsNothing()
        {
            var fetched = await DownloadAsync(Lead, Ids.NewId());

            Assert.Multiple(() =>
            {
                Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(ApiClient.Body(fetched), Is.Empty, "bodiless");
            });
        }

        [Test]
        public async Task Should_Answer404WithNoBody_When_TheJobStoredNoUpload()
        {
            var legacy = await Seed.IngestionJobAsync(World.Company, World.Banking, Ids.NewId(), "pre-160", null, Cancellation);

            var fetched = await DownloadAsync(Lead, legacy);

            Assert.Multiple(() =>
            {
                Assert.That(fetched.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
                Assert.That(ApiClient.Body(fetched), Is.Empty, "bodiless");
            });
        }

        [Test]
        public async Task Should_KeepTheFirstUpload_When_ARetryPostsDifferentContent()
        {
            var first = KeyedPass();
            var job = await PostedAsync(first, "ik-r4");
            var changed = JUnitReportBuilder.Report(JUnitReportBuilder.Case("com.acme.RefundTest", "refundsInFull", "now failing"));
            await Ci.IngestAsync(World.Banking, IngestionBodies.Junit(changed), "ik-r4", HttpStatusCode.OK, Cancellation);

            var fetched = await DownloadAsync(Lead, job.Id);

            Assert.That(fetched.Content, Is.EqualTo(first));
        }
    }

    /// <summary>A CI job's rows name the credential, not only its owner.</summary>
    public sealed class Attribution : IngestionFixture
    {
        [Test]
        public async Task Should_NameTheOwnerAndTheTokenOnTheAuditRow_When_ATokenIngests()
        {
            await PostedAsync(KeyedPass(), "ik-at-1");

            var rows = await Access.AuditRowsAsync(World.Company, "ingestion.completed", Cancellation);
            Assert.That(rows, Has.Count.EqualTo(1), "ingestion.completed rows");
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.EqualTo(World.Robot), "actor_user_id: the owner is answerable");
                Assert.That(rows[0].ActorTokenId, Is.EqualTo(World.Ci.TokenId), "actor_token_id");
            });
        }

        [Test]
        public async Task Should_NameTheCredentialAndNoPersonOnTheVerdict_When_ATokenIngests()
        {
            await PostedAsync(KeyedPass(), "ik-at-3");

            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Keyed.Id, Cancellation);
            Assert.That(execution, Has.Count.EqualTo(1), "executions");
            Assert.Multiple(() =>
            {
                Assert.That(execution[0].ExecutedBy, Is.Null, "the owner did not run the test");
                Assert.That(execution[0].ExecutedByToken, Is.EqualTo(World.Ci.TokenId), "executed_by_token");
            });
        }

        [Test]
        public async Task Should_RenderTheCredentialsName_When_TheCaseHistoryIsRead()
        {
            await PostedAsync(KeyedPass(), "ik-at-4");

            var history = await Api.Cases(Lead).HistoryAsync(World.Banking, World.Keyed.Id, HttpStatusCode.OK, Cancellation);

            Assert.That(history.Entries, Has.Count.EqualTo(1), "entries");
            Assert.Multiple(() =>
            {
                Assert.That(history.Entries[0].ExecutedByToken, Is.EqualTo(World.Ci.Name), "the name, not the id");
                Assert.That(history.Entries[0].ExecutedBy, Is.Null, "executedBy");
            });
        }

        [Test]
        public async Task Should_NameNoCredential_When_ASessionIngests()
        {
            await Api.Ingestions(RobotSession)
                .IngestAsync(World.Banking, IngestionBodies.Junit(KeyedPass()), "ik-at-2", HttpStatusCode.Created, Cancellation);

            var rows = await Access.AuditRowsAsync(World.Company, "ingestion.completed", Cancellation);
            var execution = await IngestionRows.ExecutionsOfAsync(World.Company, World.Keyed.Id, Cancellation);
            Assert.That(rows, Has.Count.EqualTo(1), "ingestion.completed rows");
            Assert.That(execution, Has.Count.EqualTo(1), "executions");
            Assert.Multiple(() =>
            {
                Assert.That(rows[0].ActorUserId, Is.EqualTo(World.Robot), "actor_user_id");
                Assert.That(rows[0].ActorTokenId, Is.Null, "actor_token_id");
                Assert.That(execution[0].ExecutedBy, Is.Null, "executed_by");
                Assert.That(execution[0].ExecutedByToken, Is.Null, "executed_by_token");
            });
        }
    }

    /// <summary>No token, no answer: nothing is seeded, so nothing but the refusal is reached.</summary>
    [Category("BothBackends")]
    public sealed class Anonymous : BothBackendsTest
    {
        [Test]
        public async Task Should_Answer401_When_AReportIsPostedAnonymously()
        {
            var body = IngestionBodies.Junit(JUnitReportBuilder.Report(JUnitReportBuilder.Case("c", "n")));

            var response = await Api.Ingestions(string.Empty).IngestRawAsync(Ids.NewId(), body, "ik-anonymous", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_TheHistoryIsReadAnonymously()
        {
            var response = await Api.Ingestions(string.Empty).ListRawAsync(Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AJobIsReadAnonymously()
        {
            var response = await Api.Ingestions(string.Empty).GetRawAsync(Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AnUploadIsDownloadedAnonymously()
        {
            var response = await Api.Ingestions(string.Empty).ReportRawAsync(Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_TheMappingsAreListedAnonymously()
        {
            var response = await Api.AutomationMappings(string.Empty).ListRawAsync(Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AMappingIsConfirmedAnonymously()
        {
            var response = await Api.AutomationMappings(string.Empty)
                .ConfirmRawAsync(Ids.NewId(), IngestionBodies.Mapping("c#n", Ids.NewId()), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_AMappingIsDeletedAnonymously()
        {
            var response = await Api.AutomationMappings(string.Empty).DeleteRawAsync(Ids.NewId(), Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }
}
