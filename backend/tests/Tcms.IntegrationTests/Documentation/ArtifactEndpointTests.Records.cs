using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Documentation;

public static partial class ArtifactEndpointTests
{
    public sealed class PinnedReports : ArtifactFixture
    {
        private const string NotFinished = "That report is not one this project has finished generating.";

        [Test]
        public async Task Should_PointAtTheReportsOwnRoute_When_ACompletedReportIsPinned()
        {
            var report = await Seed.CompletedReportAsync(Tenants.Acme, Banking, Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.PinnedReport("Release 1 numbers", report.JobId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var registered = ApiClient.Deserialize<Artifact>(response);
            Assert.Multiple(() =>
            {
                Assert.That(registered.Kind, Is.EqualTo(ArtifactKind.GENERATED_REPORT));
                Assert.That(registered.Url, Is.EqualTo($"/api/v1/projects/{Banking:D}/reports/artifacts/{report.ReportArtifactId:D}/content"));
            });
        }

        [Test]
        public async Task Should_Answer400AndRegisterNothing_When_TheReportRenderedNothing()
        {
            var job = await Seed.RunningReportJobAsync(Tenants.Acme, Banking, Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(Banking, ArtifactBodies.PinnedReport("Too early", job), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var rows = await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "reportJobId" }));
                Assert.That(ApiClient.FieldErrors(response, "reportJobId"), Is.EqualTo(new[] { NotFinished }));
                Assert.That(rows, Is.Zero);
            });
        }

        [Test]
        public async Task Should_AnswerTheSameRefusal_When_TheReportIsAnotherProjects()
        {
            var report = await Seed.CompletedReportAsync(Tenants.Acme, Tenants.Locked, Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.PinnedReport("Somebody else's", report.JobId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "reportJobId" }));
                Assert.That(ApiClient.FieldErrors(response, "reportJobId"), Is.EqualTo(new[] { NotFinished }), "a distinct message is an oracle");
            });
        }

        [Test]
        public async Task Should_Answer400OnTheJob_When_APinNamesNone()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.PinnedReport("Nothing in mind", null), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "reportJobId" }));
        }

        [Test]
        public async Task Should_Answer400OnTheJob_When_AnotherKindCarriesOne()
        {
            var report = await Seed.CompletedReportAsync(Tenants.Acme, Banking, Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.Url("An ordinary link").With("reportJobId", report.JobId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "reportJobId" }));
        }

        [Test]
        public async Task Should_Answer403_When_AReaderPins()
        {
            var report = await Seed.CompletedReportAsync(Tenants.Acme, Banking, Cancellation);

            var response = await Api.Artifacts(Reader).CreateRawAsync(
                Banking, ArtifactBodies.PinnedReport("Numbers", report.JobId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.Zero);
        }
    }

    public sealed class SignOffRecords : ArtifactFixture
    {
        [Test]
        public async Task Should_ServeTheFlag_When_ASignOffIsRegistered()
        {
            var signed = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.SignOff("March sign-off"), Cancellation);

            var row = await Api.Artifacts(Lead).RowAsync(Banking, signed.Id, Cancellation);

            Assert.That(row.WriteOnce, Is.True);
        }

        [Test]
        public async Task Should_ServeFalseAndNeverNull_When_AnOrdinaryArtifactIsRead()
        {
            var ordinary = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).ListRawAsync(Banking, null, null, Cancellation);
            var row = await Api.Artifacts(Lead).RowAsync(Banking, ordinary.Id, Cancellation);

            var served = new ServedJson(ApiClient.Body(response));
            Assert.Multiple(() =>
            {
                Assert.That(served.ItemNames(), Does.Contain("writeOnce"));
                Assert.That(served.NullItemNames(), Does.Not.Contain("writeOnce"));
                Assert.That(row.WriteOnce, Is.False);
            });
        }

        [Test]
        public async Task Should_LeaveTheFlagUnset_When_AnEditAsksForIt()
        {
            var ordinary = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.Url("Environment guide"), Cancellation);

            var response = await Api.Artifacts(Lead).EditRawAsync(
                Banking, ordinary.Id, ArtifactBodies.Edit("Environment guide", "Compliance", null).With("writeOnce", true), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, ordinary.Id, Cancellation)).WriteOnce, Is.False);
        }

        [Test]
        public async Task Should_Archive_When_TheArtifactIsASignOff()
        {
            var signed = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.SignOff("Retired sign-off"), Cancellation);

            var response = await Api.Artifacts(Lead).SetStatusRawAsync(Banking, signed.Id, "ARCHIVED", Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"circulation is not content: {response.Content}");
            Assert.That((await Api.Artifacts(Lead).RowAsync(Banking, signed.Id, Cancellation)).Status, Is.EqualTo(ArtifactStatus.ARCHIVED));
        }

        [Test]
        public async Task Should_Supersede_When_TheReplacedArtifactIsASignOff()
        {
            var signed = await Api.Artifacts(Lead).CreateAsync(Banking, ArtifactBodies.SignOff("April sign-off"), Cancellation);

            var replacement = await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.SignOff("April sign-off (corrected)").With("supersedes", signed.Id), Cancellation);

            var replaced = await Api.Artifacts(Lead).RowAsync(Banking, signed.Id, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(replaced.Status, Is.EqualTo(ArtifactStatus.SUPERSEDED));
                Assert.That(replaced.SupersededById, Is.EqualTo(replacement.Id));
            });
        }
    }

    public sealed class Reachability : ArtifactFixture
    {
        [Test]
        public async Task Should_Answer404_When_AMemberWithNoGrantReads()
        {
            var response = await Api.Artifacts(NoGrant).ListRawAsync(Banking, null, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), $"a 403 would confirm the id: {response.Content}");
        }

        [Test]
        public async Task Should_Answer404_When_TheProjectIsAnotherCompanys()
        {
            var response = await Api.Artifacts(Lead).ListRawAsync(Tenants.UmbraBanking, null, null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer404AndRegisterNothing_When_TheProjectIsUnreachable()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Tenants.Locked, ArtifactBodies.ProjectLink("Strategy", "Strategy", "https://x.example.test/a"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await DocRows.ArtifactCountAsync(Tenants.Acme, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_ShowNothingOfAcmes_When_AnOutsiderReadsTheirOwnRegister()
        {
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Strategy", "Acme's strategy", "https://wiki.example.test/acme"), Cancellation);

            var rows = await Api.Artifacts(Outsider).ListAsync(Tenants.UmbraBanking, Cancellation);

            Assert.That(rows, Is.Empty);
        }
    }

    public sealed class Response : ArtifactFixture
    {
        [Test]
        public async Task Should_NameTheMembership_When_TheAccountIsNamedDifferently()
        {
            await Seed.RenameMembershipAsync(Tenants.Acme, Tenants.Lead.UserId, "L. Lead of Acme", Cancellation);
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"), Cancellation);

            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.That(rows[0].UpdatedBy.DisplayName, Is.EqualTo("L. Lead of Acme"));
        }

        [Test]
        public async Task Should_CarryThePageId_When_ADocPageIsReferenced()
        {
            var page = await Api.DocPages(Lead).CreateAsync(Banking, DocPageBodies.Page("Test strategy"), Cancellation);

            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking, ArtifactBodies.DocPageRef("Test strategy", page.Id), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var registered = ApiClient.Deserialize<Artifact>(response);
            Assert.Multiple(() =>
            {
                Assert.That(registered.DocPageId, Is.EqualTo(page.Id));
                Assert.That(registered.Url, Is.Null);
            });
        }

        [Test]
        public async Task Should_BeginActive_When_TheBodyNamesAStatus()
        {
            var response = await Api.Artifacts(Lead).CreateRawAsync(
                Banking,
                ArtifactBodies.ProjectLink("SignOff", "Sign-off", "https://sign.example.test/a").With("status", "SUPERSEDED"),
                null,
                Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(ApiClient.Deserialize<Artifact>(response).Status, Is.EqualTo(ArtifactStatus.ACTIVE));
        }

        [Test]
        public async Task Should_AuditTheScopeAndNames_When_AnArtifactIsRegistered()
        {
            await Api.Artifacts(Lead).CreateAsync(
                Banking, ArtifactBodies.ProjectLink("Strategy", "Test strategy", "https://wiki.example.test/strategy"), Cancellation);

            var audits = await CaseWrites.AuditRowsAsync(Tenants.Acme, Cancellation);

            var registered = audits.Where(audit => audit.Action == "ARTIFACT_REGISTERED").ToList();
            Assert.That(registered, Has.Count.EqualTo(1));
            Assert.Multiple(() =>
            {
                Assert.That(registered[0].ChangeString("scope"), Is.EqualTo("PROJECT"));
                Assert.That(registered[0].ChangeString("title"), Is.EqualTo("Test strategy"));
                Assert.That(registered[0].ChangeString("category"), Is.EqualTo("Strategy"));
            });
        }

        [Test]
        public async Task Should_ServeAnEmptyRegister_When_TheProjectIsNew()
        {
            var rows = await Api.Artifacts(Lead).ListAsync(Banking, Cancellation);

            Assert.That(rows, Is.Empty, "nothing seeds a first artifact");
        }
    }
}
