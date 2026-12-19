using System.Text;
using Tcms.IntegrationTests.Harness;
using Tcms.Reporting;
using Tcms.Tenancy;

namespace Tcms.IntegrationTests.Reporting;

/// <summary>
/// The report pipeline with no HTTP in the way: a request writes a row, the worker turns it into bytes somebody can
/// download. Ported from <c>backend/src/test/java/com/tcms/reporting/ReportJobPipelineTest.java</c>.
/// </summary>
public static class ReportJobPipelineTests
{
    private const string RunSummary = "run_summary";

    [Category("DotnetOnly")]
    public abstract class PipelineFixture : DotnetOnlyTest
    {
        protected ReportJobPipelineWorld World { get; private set; } = null!;

        protected ReportJobFlow Reports => new(App, Seed, World, Cancellation);

        protected ReportJobProbe Jobs => new(Postgres.OwnerConnectionString);

        [SetUp]
        public async Task SeedTheCompanies() => World = await new ReportJobPipelineSeeder(Seed).SeedAsync(Cancellation);
    }

    public sealed class Requesting : PipelineFixture
    {
        [Test]
        public async Task Should_WriteAPendingRow_When_ALeadAsks()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(job.Status, Is.EqualTo("PENDING"));
                Assert.That(job.ProjectId, Is.EqualTo(World.Acme.Project));
                Assert.That(job.RequestedBy, Is.EqualTo(World.Lead));
                Assert.That(job.Attempts, Is.Zero);
                Assert.That(job.StartedAt, Is.Null);
                Assert.That(job.ArtifactId, Is.Null);
            });
        }

        [Test]
        public async Task Should_AnswerNotFound_When_TheCallerCannotReachTheProject()
        {
            var outcome = await Reports.RequestAsync(World.NoGrant, World.Acme.Project, RunSummary, "MD");

            var jobs = await Jobs.JobCountAsync(World.Acme.Company, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(outcome, Is.InstanceOf<ReportJobRequest.NotFound>());
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_RefuseAtRequestTime_When_TheTypeIsUnknown()
        {
            var outcome = await Reports.RequestAsync(World.Lead, World.Acme.Project, "quarterly_vanity_metrics", "MD");

            Assert.That(outcome, Is.InstanceOf<ReportJobRequest.Invalid>());
            var jobs = await Jobs.JobCountAsync(World.Acme.Company, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(((ReportJobRequest.Invalid)outcome).Errors.Keys, Is.EqualTo(new[] { "type" }));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_SayItIsNotInstalled_When_PdfIsAsked()
        {
            var outcome = await Reports.RequestAsync(World.Lead, World.Acme.Project, RunSummary, "PDF");

            Assert.That(outcome, Is.InstanceOf<ReportJobRequest.Invalid>());
            var jobs = await Jobs.JobCountAsync(World.Acme.Company, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(
                    ((ReportJobRequest.Invalid)outcome).Errors.GetValueOrDefault("format"), Has.Some.Contains("not installed"));
                Assert.That(jobs, Is.Zero);
            });
        }

        [Test]
        public async Task Should_RefuseTheParameters_When_TheyAreNotAnObject()
        {
            var outcome = await Reports.RequestAsync(
                World.Lead, World.Acme.Project, RunSummary, "MD", """["not", "an", "object"]""");

            Assert.That(outcome, Is.InstanceOf<ReportJobRequest.Invalid>());
            Assert.That(((ReportJobRequest.Invalid)outcome).Errors.Keys, Is.EqualTo(new[] { "parameters" }));
        }
    }

    public sealed class Pipeline : PipelineFixture
    {
        [Test]
        public async Task Should_HaveBytesForBothArtifacts_When_TheJobCompletes()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ran, Is.EqualTo(1));
                Assert.That(job.Status, Is.EqualTo("COMPLETED"), job.Error);
                Assert.That(job.Attempts, Is.EqualTo(1));
                Assert.That(job.StartedAt, Is.Not.Null);
                Assert.That(job.FinishedAt, Is.Not.Null);
                Assert.That(job.Error, Is.Null);
            });
            var rendered = await Jobs.ArtifactAsync(World.Acme.Company, job.ArtifactId!.Value, Cancellation);
            var model = await Jobs.ArtifactAsync(World.Acme.Company, job.ModelArtifactId!.Value, Cancellation);
            var renderedText = await Reports.ReadTextAsync(rendered.StorageKey);
            var modelText = await Reports.ReadTextAsync(model.StorageKey);
            Assert.Multiple(() =>
            {
                Assert.That(rendered.Id, Is.Not.EqualTo(model.Id));
                Assert.That(rendered.Format, Is.EqualTo("MD"));
                Assert.That(model.Format, Is.EqualTo("JSON"));
                Assert.That(renderedText, Does.Contain("Release 5.0 regression"));
                Assert.That(modelText, Does.Contain("\"title\""));
            });
        }

        [Test]
        public async Task Should_ServeTheStoredSize_When_TheJobCompletes()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");
            var pending = await Reports.PollAsync(jobId);

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var rendered = await Jobs.ArtifactAsync(World.Acme.Company, job.ArtifactId!.Value, Cancellation);
            var onDisk = Encoding.UTF8.GetByteCount(await Reports.ReadTextAsync(rendered.StorageKey));
            var completed = await Reports.PollAsync(jobId);
            Assert.Multiple(() =>
            {
                Assert.That(pending.SizeBytes, Is.Null);
                Assert.That(ran, Is.EqualTo(1));
                Assert.That(completed.SizeBytes, Is.EqualTo(onDisk));
            });
        }

        [Test]
        public async Task Should_RecordTheSelectionAndWatermark_When_TheArtifactIsWritten()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");

            await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var rendered = await Jobs.ArtifactAsync(World.Acme.Company, job.ArtifactId!.Value, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(rendered.FilterSnapshot, Does.Contain(World.Run.ToString("D")));
                Assert.That(rendered.DataWatermark, Is.Not.Null);
                Assert.That(rendered.GeneratedBy, Is.EqualTo(World.Lead));
            });
        }

        [Test]
        public async Task Should_CarryTheHeaderFilledFromTheJob_When_Rendered()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");

            await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var rendered = await Jobs.ArtifactAsync(World.Acme.Company, job.ArtifactId!.Value, Cancellation);
            var text = await Reports.ReadTextAsync(rendered.StorageKey);
            Assert.Multiple(() =>
            {
                Assert.That(text, Does.Contain("**Company:** Acme"));
                Assert.That(text, Does.Contain("**Project scope:** RJAC — Acme Product"));
                Assert.That(text, Does.Contain("**Generated by:** Lead Tester"));
                Assert.That(text, Does.Not.Contain("Lead Canonical"));
                Assert.That(text, Does.Contain("in full and no other project"));
                Assert.That(text, Does.Contain($"**Selection — runId:** {World.Run:D}"));
            });
        }

        [Test]
        public async Task Should_StateWhereTheNumbersCameFrom_When_TwoReportTypesAreRendered()
        {
            var live = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");
            var projected = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, "aggregate_execution", "MD", "{}");

            await Reports.RunWorkerAsync(World.Acme.Company);
            await Reports.RunWorkerAsync(World.Acme.Company);

            var liveJob = await Jobs.JobAsync(World.Acme.Company, live, Cancellation);
            var projectedJob = await Jobs.JobAsync(World.Acme.Company, projected, Cancellation);
            var liveArtifact = await Jobs.ArtifactAsync(World.Acme.Company, liveJob.ArtifactId!.Value, Cancellation);
            var projectedArtifact = await Jobs.ArtifactAsync(World.Acme.Company, projectedJob.ArtifactId!.Value, Cancellation);
            var liveText = await Reports.ReadTextAsync(liveArtifact.StorageKey);
            var projectedText = await Reports.ReadTextAsync(projectedArtifact.StorageKey);
            Assert.Multiple(() =>
            {
                Assert.That(liveText, Does.Contain("**Data freshness:** Live —"));
                Assert.That(projectedText, Does.Contain("**Data freshness:** As of "));
                Assert.That(projectedText, Does.Contain("execution fact projection"));
                Assert.That(projectedText, Does.Not.Contain("Live —"));
            });
        }

        [Test]
        public async Task Should_WriteOneArtifactNamedTwice_When_JsonIsAsked()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "JSON");

            await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var artifacts = await Jobs.ArtifactCountAsync(World.Acme.Company, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(job.Status, Is.EqualTo("COMPLETED"), job.Error);
                Assert.That(job.ArtifactId, Is.EqualTo(job.ModelArtifactId));
                Assert.That(artifacts, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task Should_FailTheJobWithASentence_When_TheRunIdNamesNothing()
        {
            var jobId = await Reports.AcceptedAsync(
                World.Lead, World.Acme.Project, RunSummary, "MD", $$"""{"runId":"{{Ids.NewId()}}"}""");

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var artifacts = await Jobs.ArtifactCountAsync(World.Acme.Company, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ran, Is.EqualTo(1));
                Assert.That(job.Status, Is.EqualTo("FAILED"));
                Assert.That(job.ArtifactId, Is.Null);
                Assert.That(job.Error, Is.EqualTo("This project has no run with that id"));
                Assert.That(job.Error, Does.Not.Contain("Exception"));
                Assert.That(artifacts, Is.Zero);
            });
        }

        [Test]
        public async Task Should_NotRetry_When_AJobHasFailed()
        {
            await Reports.AcceptedAsync(
                World.Lead, World.Acme.Project, RunSummary, "MD", $$"""{"runId":"{{Ids.NewId()}}"}""");
            await Reports.RunWorkerAsync(World.Acme.Company);

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            Assert.That(ran, Is.Zero);
        }
    }

    public sealed class Reaping : PipelineFixture
    {
        [Test]
        public async Task Should_FailTheClaim_When_ItIsOlderThanTheTimeout()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");
            await Reports.AbandonAsync(World.Acme.Company, jobId, TimeSpan.FromHours(1));

            var first = await Reports.RunWorkerAsync(World.Acme.Company);
            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            var second = await Reports.RunWorkerAsync(World.Acme.Company);

            Assert.Multiple(() =>
            {
                Assert.That(first, Is.EqualTo(1));
                Assert.That(job.Status, Is.EqualTo("FAILED"));
                Assert.That(job.Error, Does.Contain("stopped before it finished"));
                Assert.That(job.Error, Does.Not.Contain("Exception"));
                Assert.That(job.ArtifactId, Is.Null);
                Assert.That(second, Is.Zero);
            });
        }

        [Test]
        public async Task Should_LeaveTheClaim_When_ItIsYoungerThanTheTimeout()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");
            await Reports.AbandonAsync(World.Acme.Company, jobId, TimeSpan.FromMinutes(1));

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ran, Is.Zero);
                Assert.That(job.Status, Is.EqualTo("RUNNING"));
            });
        }

        [Test]
        public async Task Should_LeaveAnotherCompanysClaim_When_Sweeping()
        {
            var umbraJob = await Reports.AcceptedAsync(World.UmbraLead, World.Umbra.Project, RunSummary, "MD");
            await Reports.AbandonAsync(World.Umbra.Company, umbraJob, TimeSpan.FromHours(1));

            var ran = await Reports.RunWorkerAsync(World.Acme.Company);

            var job = await Jobs.JobAsync(World.Umbra.Company, umbraJob, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(ran, Is.Zero);
                Assert.That(job.Status, Is.EqualTo("RUNNING"));
            });
        }
    }

    public sealed class Isolation : PipelineFixture
    {
        [Test]
        public async Task Should_RunOnlyTheOpenCompanysJob_When_BothHaveOne()
        {
            var acmeJob = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");
            var umbraJob = await Reports.AcceptedAsync(World.UmbraLead, World.Umbra.Project, RunSummary, "MD");

            var umbraRan = await Reports.RunWorkerAsync(World.Umbra.Company);
            var umbraAfter = await Jobs.JobAsync(World.Umbra.Company, umbraJob, Cancellation);
            var acmeUntouched = await Jobs.JobAsync(World.Acme.Company, acmeJob, Cancellation);
            var acmeRan = await Reports.RunWorkerAsync(World.Acme.Company);
            var acmeAfter = await Jobs.JobAsync(World.Acme.Company, acmeJob, Cancellation);

            Assert.Multiple(() =>
            {
                Assert.That(umbraRan, Is.EqualTo(1));
                Assert.That(umbraAfter.Status, Is.EqualTo("COMPLETED"), umbraAfter.Error);
                Assert.That(acmeUntouched.Status, Is.EqualTo("PENDING"));
                Assert.That(acmeRan, Is.EqualTo(1));
                Assert.That(acmeAfter.Status, Is.EqualTo("COMPLETED"), acmeAfter.Error);
            });
        }

        [Test]
        public async Task Should_Refuse_When_NoCompanyIsOpen()
        {
            var jobId = await Reports.AcceptedAsync(World.Lead, World.Acme.Project, RunSummary, "MD");

            var refusal = Assert.ThrowsAsync<CompanyContextMissingException>(() => Reports.RunWorkerWithNoCompanyAsync());

            var job = await Jobs.JobAsync(World.Acme.Company, jobId, Cancellation);
            Assert.Multiple(() =>
            {
                Assert.That(refusal!.Message, Does.Contain("company"));
                Assert.That(job.Status, Is.EqualTo("PENDING"));
            });
        }
    }
}
