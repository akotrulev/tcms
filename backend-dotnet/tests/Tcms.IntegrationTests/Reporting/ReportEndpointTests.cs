using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Clients;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The report operations over HTTP and the two permission keys that decide them: <c>report:view</c> and
/// <c>report:export</c>. Ported from <c>backend/src/test/java/com/tcms/reporting/ReportEndpointTest.java</c>. The fixtures add
/// instance-level custom roles, so they run alone and drop them.
/// </summary>
public static class ReportEndpointTests
{
    private const string Title = "Run summary";

    [Category("BothBackends")]
    [NonParallelizable]
    public abstract class ReportEndpointFixture : BothBackendsTest
    {
        protected ReportEndpointWorld World { get; private set; } = null!;

        protected ReportClient Lead { get; private set; } = null!;

        /// <summary>Holds <c>report:view</c> and not <c>report:export</c>.</summary>
        protected ReportClient ScreenOnly { get; private set; } = null!;

        /// <summary>Sees the project and holds neither report key.</summary>
        protected ReportClient ReportBlind { get; private set; } = null!;

        protected ReportClient NoGrant { get; private set; } = null!;

        protected ReportClient Anonymous => Api.Reports(string.Empty);

        protected ReportRequestFlow Reports => new(World, Lead, Cancellation);

        protected static ReportJobProbe Jobs => new(Suite.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheWorld()
        {
            World = await new ReportEndpointSeeder(Seed).SeedAsync(Cancellation);
            Lead = Api.Reports(await IssuedSessionAsync(World.Lead, World.Acme));
            ScreenOnly = Api.Reports(await IssuedSessionAsync(World.ScreenOnly, World.Acme));
            ReportBlind = Api.Reports(await IssuedSessionAsync(World.ReportBlind, World.Acme));
            NoGrant = Api.Reports(await IssuedSessionAsync(World.NoGrant, World.Acme));
        }

        [TearDown]
        public async Task DropTheCustomRoles()
        {
            await Seed.DropCustomRoleAsync(World.Acme, World.ScreenOnlyRole, Cancellation);
            await Seed.DropCustomRoleAsync(World.Acme, World.ReportBlindRole, Cancellation);
        }
    }

    public sealed class Generating : ReportEndpointFixture
    {
        [Test]
        public async Task Should_QueueNothingAndAnswerTheFirstJob_When_TheIdempotencyKeyIsReplayed()
        {
            var key = $"generate-once-{Ids.NewId():N}";
            var body = ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run);

            var first = await Lead.GenerateRawAsync(World.Project, body, key, Cancellation);
            var retry = await Lead.GenerateRawAsync(World.Project, body, key, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), first.Content);
                Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
            });
            Assert.Multiple(() =>
            {
                Assert.That(
                    ApiClient.Deserialize<ReportJob>(retry).JobId, Is.EqualTo(ApiClient.Deserialize<ReportJob>(first).JobId));
                Assert.That(ApiClient.Header(retry, "Location"), Is.EqualTo(ApiClient.Header(first, "Location")));
            });
        }

        [Test]
        public async Task Should_QueueAnotherJob_When_TheKeyDiffersOrIsAbsent()
        {
            var body = ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run);

            var first = await Lead.GenerateRawAsync(World.Project, body, $"gen-a-{Ids.NewId():N}", Cancellation);
            var second = await Lead.GenerateRawAsync(World.Project, body, $"gen-b-{Ids.NewId():N}", Cancellation);
            var keyless = await Lead.GenerateAsync(World.Project, body, HttpStatusCode.Accepted, Cancellation);

            var firstId = ApiClient.Deserialize<ReportJob>(first).JobId;
            var secondId = ApiClient.Deserialize<ReportJob>(second).JobId;
            Assert.That(new[] { firstId, secondId, keyless.JobId }, Is.Unique);
        }

        [Test]
        public async Task Should_Answer202WithAResolvingLocation_When_ALeadAsks()
        {
            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted), response.Content);
            var job = ApiClient.Deserialize<ReportJob>(response);
            var location = ApiClient.Header(response, "Location");
            Assert.Multiple(() =>
            {
                Assert.That(
                    new ServedJson(ApiClient.Body(response)).Names(),
                    Is.SupersetOf(new[] { "jobId", "type", "status", "format", "downloadUrl", "modelUrl", "error" }));
                Assert.That(job.Status.ToString(), Is.EqualTo("PENDING"));
                Assert.That(job.DownloadUrl, Is.Null);
                Assert.That(location, Is.EqualTo($"/api/v1/projects/{World.Project:D}/reports/jobs/{job.JobId:D}"));
            });
            var followed = await Lead.FollowRawAsync(location!, Cancellation);
            Assert.That(followed.StatusCode, Is.EqualTo(HttpStatusCode.OK), followed.Content);
        }

        [Test]
        public async Task Should_Answer403AndQueueNothing_When_TheCallerHoldsOnlyTheViewKey()
        {
            var response = await ScreenOnly.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            var jobs = await Jobs.JobCountAsync(World.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Contain("permission"));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer403AndQueueNothing_When_TheCallerHoldsNeitherKey()
        {
            var response = await ReportBlind.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
            Assert.That(await Jobs.JobCountAsync(World.Acme, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer404AndQueueNothing_When_TheMemberHasNoGrant()
        {
            var response = await NoGrant.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await Jobs.JobCountAsync(World.Acme, Cancellation), Is.Zero);
        }

        [Test]
        public async Task Should_Answer404_When_TheProjectIsAnotherCompanys()
        {
            var response = await Lead.GenerateRawAsync(
                World.UmbraProject, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer400NamingTheMissingRenderer_When_PdfIsAsked()
        {
            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "PDF", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var jobs = await Jobs.JobCountAsync(World.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.FieldErrors(response, "format"), Has.Some.Contains("not installed"));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer400OnTheFormat_When_ItCannotBeSpelled()
        {
            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "DOCX", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("format"));
        }

        [Test]
        public async Task Should_Answer401_When_GenerateCarriesNoToken()
        {
            var response = await Anonymous.GenerateRawAsync(
                World.Project, ReportBodies.Generate(ReportBodies.RunSummary, "MD", World.Run), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Polling : ReportEndpointFixture
    {
        [Test]
        public async Task Should_ServeTheJob_When_TheCallerHoldsOnlyTheViewKey()
        {
            var jobId = await Reports.RequestedAsync(Lead, World.Project, "MD");

            var job = await ScreenOnly.JobAsync(World.Project, jobId, Cancellation);

            Assert.That(job.JobId, Is.EqualTo(jobId));
        }

        [Test]
        public async Task Should_Answer403_When_ThePollerHoldsNeitherKey()
        {
            var jobId = await Reports.RequestedAsync(Lead, World.Project, "MD");

            var response = await ReportBlind.JobRawAsync(World.Project, jobId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_CarryTheDownloadAndModelUrls_When_TheJobCompletes()
        {
            var jobId = await Reports.RequestedAsync(Lead, World.Project, "MD");
            await Reports.CompletedAsync(World.Project, jobId);

            var response = await Lead.JobRawAsync(World.Project, jobId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var job = ApiClient.Deserialize<ReportJob>(response);
            Assert.Multiple(() =>
            {
                Assert.That(job.Status.ToString(), Is.EqualTo("COMPLETED"));
                Assert.That(job.Error, Is.Null);
                Assert.That(job.DownloadUrl, Does.StartWith($"/api/v1/projects/{World.Project:D}/reports/artifacts/"));
                Assert.That(job.DownloadUrl, Does.EndWith("/content"));
                Assert.That(job.ModelUrl, Is.EqualTo($"/api/v1/projects/{World.Project:D}/reports/jobs/{jobId:D}/model"));
                Assert.That(new ServedJson(ApiClient.Body(response)).NullNames(), Does.Not.Contain("requestedAt"));
            });
        }

        [Test]
        public async Task Should_OfferNoModel_When_TheJobIsUnfinished()
        {
            await Reports.AwaitWorkerQuietAsync();
            var jobId = await Reports.RequestedAsync(Lead, World.Project, "MD");

            var job = await Lead.JobAsync(World.Project, jobId, Cancellation);
            var model = await Lead.ModelRawAsync(World.Project, jobId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(job.ModelUrl, Is.Null);
                Assert.That(model.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), model.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheJobIdNamesNothing()
        {
            var response = await Lead.JobRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_ScopeTheJobToTheProjectInThePath_When_TheCallerHoldsBoth()
        {
            var jobId = await Reports.RequestedAsync(Lead, World.Sibling, "MD");

            var elsewhere = await Lead.JobRawAsync(World.Project, jobId, Cancellation);
            var own = await Lead.JobRawAsync(World.Sibling, jobId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), elsewhere.Content);
                Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_ThePollerHasNoGrant()
        {
            var jobId = await Reports.RequestedAsync(Lead, World.Project, "MD");

            var response = await NoGrant.JobRawAsync(World.Project, jobId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_ThePollCarriesNoToken()
        {
            var response = await Anonymous.JobRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Model : ReportEndpointFixture
    {
        [Test]
        public async Task Should_ServeTheModelInline_When_TheCallerHoldsOnlyTheViewKey()
        {
            var jobId = await Reports.CompletedJobAsync(World.Project, "MD");

            var response = await ScreenOnly.ModelRawAsync(World.Project, jobId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var document = new ServedJson(ApiClient.Body(response));
            Assert.Multiple(() =>
            {
                Assert.That(response.ContentType, Does.StartWith("application/json"));
                Assert.That(ApiClient.Header(response, "Content-Disposition"), Is.Null);
                Assert.That(document.NamesAt("header"), Is.Not.Empty);
                Assert.That(document.TextAt("report", "title"), Does.Contain(Title));
            });
        }

        [Test]
        public async Task Should_RefuseTheDownload_When_TheCallerHoldsOnlyTheViewKey()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "MD");

            var response = await ScreenOnly.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_TheReaderHoldsNeitherKey()
        {
            var jobId = await Reports.CompletedJobAsync(World.Project, "MD");

            var response = await ReportBlind.ModelRawAsync(World.Project, jobId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
                Assert.That(ApiClient.Body(response), Is.Empty);
            });
        }

        [Test]
        public async Task Should_ScopeTheModelToTheProjectInThePath_When_TheCallerHoldsBoth()
        {
            var jobId = await Reports.CompletedJobAsync(World.Sibling, "MD");

            var elsewhere = await Lead.ModelRawAsync(World.Project, jobId, Cancellation);
            var own = await Lead.ModelRawAsync(World.Sibling, jobId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), elsewhere.Content);
                Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheReaderHasNoGrant()
        {
            var jobId = await Reports.CompletedJobAsync(World.Project, "MD");

            var response = await NoGrant.ModelRawAsync(World.Project, jobId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_TheModelReadCarriesNoToken()
        {
            var response = await Anonymous.ModelRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Listing : ReportEndpointFixture
    {
        [Test]
        public async Task Should_AnswerAnEmptyList_When_TheProjectHasNoJobs()
        {
            var jobs = await Lead.JobsAsync(World.Sibling, Cancellation);

            Assert.That(jobs, Is.Empty);
        }

        [Test]
        public async Task Should_ListEveryJobNewestFirst_When_AnotherMemberReads()
        {
            var first = await Reports.RequestedAsync(Lead, World.Project, "MD");
            var second = await Reports.RequestedAsync(Lead, World.Project, "MD");

            var jobs = await ScreenOnly.JobsAsync(World.Project, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(jobs.Select(job => job.JobId), Is.SupersetOf(new[] { first, second }));
                Assert.That(jobs.Select(job => job.RequestedAt), Is.Ordered.Descending);
            });
        }

        [Test]
        public async Task Should_LeaveOutASiblingProjectsJob_When_Listing()
        {
            var sibling = await Reports.RequestedAsync(Lead, World.Sibling, "MD");

            var here = await Lead.JobsAsync(World.Project, Cancellation);
            var there = await Lead.JobsAsync(World.Sibling, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(here.Select(job => job.JobId), Does.Not.Contain(sibling));
                Assert.That(there.Select(job => job.JobId), Does.Contain(sibling));
            });
        }

        [Test]
        public async Task Should_Answer403_When_TheListerHoldsNeitherKey()
        {
            var response = await ReportBlind.JobsRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheListerHasNoGrant()
        {
            var response = await NoGrant.JobsRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_TheJobListCarriesNoToken()
        {
            var response = await Anonymous.JobsRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Capabilities : ReportEndpointFixture
    {
        [Test]
        public async Task Should_ListHtmlAndMarkdownOnly_When_AskedWhatItRenders()
        {
            var capabilities = await ScreenOnly.CapabilitiesAsync(World.Project, Cancellation);

            Assert.That(capabilities.Formats.Select(format => format.ToString()), Is.EqualTo(new[] { "HTML", "MD" }));
        }

        [Test]
        public async Task Should_AcceptWhatItListsAndRefusePdf_When_Generating()
        {
            var capabilities = await Lead.CapabilitiesAsync(World.Project, Cancellation);

            var offered = await Reports.GenerateStatusesAsync(Lead, capabilities.Formats.Select(format => format.ToString()));
            var pdf = await Reports.GenerateStatusesAsync(Lead, ["PDF"]);

            Assert.Multiple(() =>
            {
                Assert.That(offered, Is.EqualTo(new[] { HttpStatusCode.Accepted, HttpStatusCode.Accepted }));
                Assert.That(pdf, Is.EqualTo(new[] { HttpStatusCode.BadRequest }));
            });
        }

        [Test]
        public async Task Should_CostTheViewKey_When_Asked()
        {
            var viewer = await ScreenOnly.CapabilitiesRawAsync(World.Project, Cancellation);
            var blind = await ReportBlind.CapabilitiesRawAsync(World.Project, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(viewer.StatusCode, Is.EqualTo(HttpStatusCode.OK), viewer.Content);
                Assert.That(blind.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), blind.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheMemberHasNoGrant()
        {
            var response = await NoGrant.CapabilitiesRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_NameTheReportTypesInOrder_When_Asked()
        {
            var capabilities = await ScreenOnly.CapabilitiesAsync(World.Project, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(capabilities.Types, Does.Contain(ReportBodies.RunSummary));
                Assert.That(capabilities.Types, Is.Ordered.Using((System.Collections.IComparer)StringComparer.Ordinal));
            });
        }

        [Test]
        public async Task Should_NameEveryListedType_When_AnUnknownTypeIsRefused()
        {
            var capabilities = await Lead.CapabilitiesAsync(World.Project, Cancellation);

            var refusal = await Lead.GenerateRawAsync(
                World.Project, new CaseBody().With("type", "no_such_report").With("format", "MD"), null, Cancellation);

            Assert.That(refusal.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refusal.Content);
            var body = ApiClient.Body(refusal);
            Assert.Multiple(() =>
            {
                Assert.That(capabilities.Types, Is.Not.Empty);
                Assert.That(capabilities.Types.Where(type => !body.Contains(type, StringComparison.Ordinal)), Is.Empty, body);
            });
        }

        [Test]
        public async Task Should_Answer401_When_TheCapabilitiesReadCarriesNoToken()
        {
            var response = await Anonymous.CapabilitiesRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Downloading : ReportEndpointFixture
    {
        [Test]
        public async Task Should_ServeTheBytesAsANamedAttachment_When_ALeadDownloads()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "MD");

            var response = await Lead.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            var disposition = ApiClient.Header(response, "Content-Disposition");
            Assert.Multiple(() =>
            {
                Assert.That(disposition, Does.StartWith("attachment; "));
                Assert.That(disposition, Does.Contain("run_summary"));
                Assert.That(disposition, Does.EndWith(".md\""));
                Assert.That(response.ContentType, Does.StartWith("text/markdown"));
                Assert.That(ApiClient.Body(response), Does.Contain(Title));
            });
        }

        [Test]
        public async Task Should_ServeHtmlAsHtml_When_HtmlWasAsked()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "HTML");

            var response = await Lead.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(response.ContentType, Does.StartWith("text/html"));
                Assert.That(ApiClient.Header(response, "Content-Disposition"), Does.EndWith(".html\""));
                Assert.That(ApiClient.Body(response), Does.StartWith("<!DOCTYPE html>"));
                Assert.That(ApiClient.Body(response), Does.Contain("<h1>Run summary"));
            });
        }

        [Test]
        public async Task Should_Answer403WithNoBody_When_TheCallerHoldsOnlyTheViewKey()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "MD");

            var response = await ScreenOnly.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
                Assert.That(ApiClient.Body(response), Is.Empty);
            });
        }

        [Test]
        public async Task Should_Answer403_When_TheDownloaderHoldsNeitherKey()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "MD");

            var response = await ReportBlind.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_Answer404_When_TheArtifactIdNamesNothing()
        {
            var response = await Lead.ContentRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_ScopeTheArtifactToTheProjectInThePath_When_TheCallerHoldsBoth()
        {
            var artifactId = await Reports.ArtifactAsync(World.Sibling, "MD");

            var elsewhere = await Lead.ContentRawAsync(World.Project, artifactId, Cancellation);
            var own = await Lead.ContentRawAsync(World.Sibling, artifactId, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(elsewhere.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), elsewhere.Content);
                Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), own.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheDownloaderHasNoGrant()
        {
            var artifactId = await Reports.ArtifactAsync(World.Project, "MD");

            var response = await NoGrant.ContentRawAsync(World.Project, artifactId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_TheDownloadCarriesNoToken()
        {
            var response = await Anonymous.ContentRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Definitions : ReportEndpointFixture
    {
        [Test]
        public async Task Should_Answer201WithTheCallerAsOwner_When_Saving()
        {
            var response = await Lead.SaveRawAsync(
                World.Project, ReportBodies.Definition("Release 5.0 regression", World.Run), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            var saved = ApiClient.Deserialize<ReportDefinition>(response);
            var served = new ServedJson(ApiClient.Body(response));
            Assert.Multiple(() =>
            {
                Assert.That(served.Names(), Is.SupersetOf(new[] { "id", "type", "name", "parameters", "owner" }));
                Assert.That(saved.Type, Is.EqualTo(ReportBodies.RunSummary));
                Assert.That(saved.Name, Is.EqualTo("Release 5.0 regression"));
                Assert.That(served.TextAt("parameters", "runId"), Is.EqualTo(World.Run.ToString("D")));
                Assert.That(saved.Owner.Id, Is.EqualTo(World.Lead));
            });
        }

        [Test]
        public async Task Should_ListOnlyTheCallersDefinitions_When_TwoMembersSaved()
        {
            await Reports.SavedAsync(Lead, World.Project, "Lead's cycle report");
            await Reports.SavedAsync(ScreenOnly, World.Project, "Screen-only's cycle report");

            var leads = await Reports.DefinitionNamesAsync(Lead, World.Project);
            var screens = await Reports.DefinitionNamesAsync(ScreenOnly, World.Project);

            Assert.Multiple(() =>
            {
                Assert.That(leads, Is.EqualTo(new[] { "Lead's cycle report" }));
                Assert.That(screens, Is.EqualTo(new[] { "Screen-only's cycle report" }));
            });
        }

        [Test]
        public async Task Should_Save_When_TheCallerHoldsOnlyTheViewKey()
        {
            var response = await ScreenOnly.SaveRawAsync(World.Project, ReportBodies.Definition("Mine", World.Run), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        }

        [Test]
        public async Task Should_Answer403ToAllThree_When_TheCallerHoldsNeitherKey()
        {
            var id = await Reports.SavedAsync(Lead, World.Project, "Lead's");

            var list = await ReportBlind.DefinitionsRawAsync(World.Project, Cancellation);
            var save = await ReportBlind.SaveRawAsync(World.Project, ReportBodies.Definition("Theirs", World.Run), Cancellation);
            var delete = await ReportBlind.DeleteDefinitionRawAsync(World.Project, id, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), list.Content);
                Assert.That(save.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), save.Content);
                Assert.That(delete.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), delete.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheMemberHasNoGrant()
        {
            var list = await NoGrant.DefinitionsRawAsync(World.Project, Cancellation);
            var save = await NoGrant.SaveRawAsync(World.Project, ReportBodies.Definition("Theirs", World.Run), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), list.Content);
                Assert.That(save.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), save.Content);
            });
        }

        [Test]
        public async Task Should_Answer404_When_TheProjectIsAnotherCompanys()
        {
            var list = await Lead.DefinitionsRawAsync(World.UmbraProject, Cancellation);
            var save = await Lead.SaveRawAsync(World.UmbraProject, ReportBodies.Definition("Theirs", World.Run), Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), list.Content);
                Assert.That(save.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), save.Content);
            });
        }

        [Test]
        public async Task Should_NameBothFields_When_TheTypeIsUnknownAndTheNameBlank()
        {
            var body = new CaseBody().With("type", "trend").With("name", "   ").With("parameters", new CaseBody());

            var response = await Lead.SaveRawAsync(World.Project, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Is.SupersetOf(new[] { "type", "name" }));
                Assert.That(ApiClient.FieldErrors(response, "type"), Has.Some.Contains(ReportBodies.RunSummary));
            });
        }

        [Test]
        public async Task Should_Answer400OnTheParameters_When_TheyAreNotAnObject()
        {
            var body = new CaseBody().With("type", ReportBodies.RunSummary).With("name", "Odd").With("parameters", "runId");

            var response = await Lead.SaveRawAsync(World.Project, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("parameters"));
        }

        [Test]
        public async Task Should_SaveAnEmptyObject_When_NoParametersAreSent()
        {
            var body = new CaseBody().With("type", ReportBodies.RunSummary).With("name", "Everything");

            var response = await Lead.SaveRawAsync(World.Project, body, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
            Assert.That(new ServedJson(ApiClient.Body(response)).NamesAt("parameters"), Is.Empty);
        }

        [Test]
        public async Task Should_Answer204AndLeaveTheList_When_Deleted()
        {
            var id = await Reports.SavedAsync(Lead, World.Project, "Temporary");

            var response = await Lead.DeleteDefinitionRawAsync(World.Project, id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            Assert.That(await Reports.DefinitionNamesAsync(Lead, World.Project), Is.Empty);
        }

        [Test]
        public async Task Should_Answer404AndKeepIt_When_TheDefinitionIsAnotherPersons()
        {
            var id = await Reports.SavedAsync(Lead, World.Project, "Lead's");

            var response = await ScreenOnly.DeleteDefinitionRawAsync(World.Project, id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await Reports.DefinitionNamesAsync(Lead, World.Project), Is.EqualTo(new[] { "Lead's" }));
        }

        [Test]
        public async Task Should_Answer404AndKeepIt_When_DeletedThroughASiblingProject()
        {
            var id = await Reports.SavedAsync(Lead, World.Project, "Lead's");

            var response = await Lead.DeleteDefinitionRawAsync(World.Sibling, id, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(await Reports.DefinitionNamesAsync(Lead, World.Project), Is.EqualTo(new[] { "Lead's" }));
        }

        [Test]
        public async Task Should_Answer404_When_TheDefinitionIdNamesNothing()
        {
            var response = await Lead.DeleteDefinitionRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
        }

        [Test]
        public async Task Should_Answer401_When_TheDefinitionListCarriesNoToken()
        {
            var response = await Anonymous.DefinitionsRawAsync(World.Project, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_TheSaveCarriesNoToken()
        {
            var response = await Anonymous.SaveRawAsync(World.Project, ReportBodies.Definition("Mine", World.Run), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Should_Answer401_When_TheDeleteCarriesNoToken()
        {
            var response = await Anonymous.DeleteDefinitionRawAsync(World.Project, Ids.NewId(), Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    public sealed class Regenerating : ReportEndpointFixture
    {
        [Test]
        public async Task Should_TakeTypeAndSelectionFromTheDefinition_When_OnlyItsIdIsSent()
        {
            var definitionId = await Reports.SavedAsync(Lead, World.Project, "Release 5.0 regression");

            var job = await Lead.GenerateAsync(
                World.Project, ReportBodies.Regenerate(definitionId), HttpStatusCode.Accepted, Cancellation);

            var stored = await Jobs.JobAsync(World.Acme, job.JobId, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(job.Type, Is.EqualTo(ReportBodies.RunSummary));
                Assert.That(stored.DefinitionId, Is.EqualTo(definitionId));
                Assert.That(stored.Parameters, Does.Contain(World.Run.ToString("D")));
            });
        }

        [Test]
        public async Task Should_OverrideKeyByKey_When_TheRequestSendsParameters()
        {
            var saved = await Lead.SaveAsync(
                World.Project,
                new CaseBody()
                    .With("type", ReportBodies.RunSummary)
                    .With("name", "Cycle")
                    .With("parameters", new CaseBody().With("runId", World.Run.ToString("D")).With("note", "as saved")),
                Cancellation);

            var job = await Lead.GenerateAsync(
                World.Project,
                ReportBodies.Regenerate(saved.Id).With("parameters", new CaseBody().With("note", "this run")),
                HttpStatusCode.Accepted,
                Cancellation);

            var parameters = new ServedJson((await Jobs.JobAsync(World.Acme, job.JobId, Cancellation)).Parameters);
            Assert.Multiple(() =>
            {
                Assert.That(parameters.Text("note"), Is.EqualTo("this run"));
                Assert.That(parameters.Text("runId"), Is.EqualTo(World.Run.ToString("D")));
            });
        }

        [Test]
        public async Task Should_Answer400OnTheType_When_ItContradictsTheSavedOne()
        {
            var definitionId = await Reports.SavedAsync(Lead, World.Project, "Cycle");

            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Regenerate(definitionId).With("type", "trend"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var jobs = await Jobs.JobCountAsync(World.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("type"));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer400AndQueueNothing_When_TheDefinitionIsAnotherPersons()
        {
            var definitionId = await Reports.SavedAsync(ScreenOnly, World.Project, "Not the lead's");

            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Regenerate(definitionId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            var jobs = await Jobs.JobCountAsync(World.Acme, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ApiClient.ErrorFields(response), Does.Contain("definitionId"));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_Answer400_When_TheDefinitionIsASiblingProjects()
        {
            var definitionId = await Reports.SavedAsync(Lead, World.Sibling, "The other project's");

            var response = await Lead.GenerateRawAsync(
                World.Project, ReportBodies.Regenerate(definitionId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.ErrorFields(response), Does.Contain("definitionId"));
        }

        [Test]
        public async Task Should_Answer403_When_TheOwnerHoldsOnlyTheViewKey()
        {
            var definitionId = await Reports.SavedAsync(ScreenOnly, World.Project, "Mine to save, not to run");

            var response = await ScreenOnly.GenerateRawAsync(
                World.Project, ReportBodies.Regenerate(definitionId), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        }

        [Test]
        public async Task Should_Answer400OnTheType_When_NeitherTypeNorDefinitionIsSent()
        {
            var response = await Lead.GenerateRawAsync(World.Project, new CaseBody().With("format", "MD"), null, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
            Assert.That(ApiClient.FieldErrors(response, "type"), Has.Some.Contains(ReportBodies.RunSummary));
        }

        [Test]
        public async Task Should_KeepTheArtifacts_When_TheDefinitionIsDeleted()
        {
            var definitionId = await Reports.SavedAsync(Lead, World.Project, "Release 5.0 regression");
            var accepted = await Lead.GenerateAsync(
                World.Project, ReportBodies.Regenerate(definitionId), HttpStatusCode.Accepted, Cancellation);
            var completed = await Reports.CompletedAsync(World.Project, accepted.JobId);
            var before = await Jobs.DefinitionArtifactCountAsync(World.Acme, definitionId, Cancellation);

            var response = await Lead.DeleteDefinitionRawAsync(World.Project, definitionId, Cancellation);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
            var after = await Jobs.DefinitionArtifactCountAsync(World.Acme, definitionId, Cancellation);
            var artifacts = await Jobs.ArtifactCountAsync(World.Acme, Cancellation);
            var job = await Lead.JobAsync(World.Project, accepted.JobId, Cancellation);
            var download = await Lead.FollowRawAsync(job.DownloadUrl!, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(completed.Status.ToString(), Is.EqualTo("COMPLETED"), completed.Error);
                Assert.That(before, Is.Positive);
                Assert.That(artifacts, Is.Positive);
                Assert.That(after, Is.Zero);
                Assert.That(download.StatusCode, Is.EqualTo(HttpStatusCode.OK), download.Content);
            });
        }
    }
}
