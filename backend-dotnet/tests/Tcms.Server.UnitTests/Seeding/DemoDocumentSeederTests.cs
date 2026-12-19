using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Tcms.Documentation.Artifacts;
using Tcms.Documentation.Pages;
using Tcms.Reporting;
using Tcms.Server.Seeding;
using ArtifactView = Tcms.Http.Contract.Artifact;
using DocPageView = Tcms.Http.Contract.DocPage;
using ReportJobView = Tcms.Http.Contract.ReportJob;

namespace Tcms.Server.UnitTests.Seeding;

[TestFixture]
public sealed class DemoDocumentSeederTests
{
    private IDocPageWriteService pages = null!;
    private IArtifactWriteService artifacts = null!;
    private IReportJobService reportJobs = null!;
    private IReportJobRunner runner = null!;
    private DemoSeedReport report = null!;
    private DemoDocumentSeeder seeder = null!;

    [SetUp]
    public void SetUp()
    {
        pages = Substitute.For<IDocPageWriteService>();
        artifacts = Substitute.For<IArtifactWriteService>();
        reportJobs = Substitute.For<IReportJobService>();
        runner = Substitute.For<IReportJobRunner>();
        report = new DemoSeedReport();
        seeder = new DemoDocumentSeeder(pages, artifacts, reportJobs, runner, NullLogger<DemoDocumentSeeder>.Instance);
        pages.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(call =>
            new DocPageWrite.Created(Views.Of<DocPageView>(new { id = Ids.Of(call.Arg<DocPageBody>()?.Title ?? "") })));
        artifacts.CreateAsync(default, default, default!, default, default)
            .ReturnsForAnyArgs(new ArtifactWrite.Created(Views.Of<ArtifactView>(new { })));
    }

    [TestCase(true, 3)]
    [TestCase(false, 2)]
    public async Task Should_PublishTheParentAndLeaveTheRestDrafts_When_Documenting(bool full, int count)
    {
        await seeder.DocumentationAsync(Fixed.Cast, Fixed.Project, full, report, "label", CancellationToken.None);

        await pages.ReceivedWithAnyArgs(count).CreateAsync(default, default, default!, default, default);
        await pages.Received(1).SetStatusAsync(
            Ids.Of("lead"),
            Fixed.Project,
            Ids.Of("Test approach"),
            new DocPageStatusBody("PUBLISHED"),
            Arg.Any<CancellationToken>());
        await pages.ReceivedWithAnyArgs(1).SetStatusAsync(default, default, default, default!, default);
    }

    [Test]
    public async Task Should_RefuseAndStop_When_TheParentPageIsInvalid()
    {
        pages.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new DocPageWrite.Invalid(
            new Dictionary<string, IReadOnlyList<string>> { ["title"] = ["too long"] }));

        await seeder.DocumentationAsync(Fixed.Cast, Fixed.Project, true, report, "label", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(report.Render(), Does.Contain("Doc page 'Test approach' was refused: Invalid {title=[too long]}"));
            Assert.That(report.Render(), Does.Not.Contain("documentation tree"));
        });
        await pages.ReceivedWithAnyArgs(1).CreateAsync(default, default, default!, default, default);
    }

    [Test]
    public async Task Should_NameTheOutcome_When_APageIsRefusedOtherwise()
    {
        pages.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new DocPageWrite.Forbidden());

        await seeder.DocumentationAsync(Fixed.Cast, Fixed.Project, true, report, "label", CancellationToken.None);

        Assert.That(report.Render(), Does.Contain("Doc page 'Test approach' was refused: Forbidden"));
    }

    [Test]
    public async Task Should_KeyEachArtifactByItsTitle_When_Cataloguing()
    {
        await seeder.ArtifactsAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);

        await artifacts.Received(1).CreateAsync(
            Ids.Of("lead"),
            Fixed.Project,
            Arg.Is<ArtifactBody>(body => body.Kind == "EXTERNAL_URL" && body.Category == "Reference"),
            DemoIdempotency.Key(Fixed.Project, "artifact", "Payments sandbox test cards"),
            Arg.Any<CancellationToken>());
        Assert.That(report.IsComplete, Is.True);
    }

    [Test]
    public async Task Should_Refuse_When_AnArtifactIsNotCreated()
    {
        artifacts.CreateAsync(default, default, default!, default, default).ReturnsForAnyArgs(new ArtifactWrite.Forbidden());

        await seeder.ArtifactsAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);

        Assert.That(report.Render(), Does.Contain("Artifact 'Payments sandbox test cards' was refused: Forbidden"));
    }

    [TestCase(1, "1 generated report\n")]
    [TestCase(2, "2 generated reports\n")]
    public async Task Should_DrainTheQueueAndCount_When_AReportIsAccepted(int generated, string line)
    {
        reportJobs.RequestAsync(default, default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(new ReportJobRequest.Accepted(Views.Of<ReportJobView>(new { })));
        runner.RunPendingJobsAsync(Arg.Any<CancellationToken>()).Returns(generated);

        await seeder.ReportsAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);

        Assert.That(report.Render(), Does.Contain(line));
    }

    [Test]
    public async Task Should_NoteAndRunNothing_When_TheReportIsNotAccepted()
    {
        reportJobs.RequestAsync(default, default, default, default, default, default, default, default)
            .ReturnsForAnyArgs(new ReportJobRequest.Forbidden());

        await seeder.ReportsAsync(Fixed.Cast, Fixed.Project, report, "label", CancellationToken.None);

        Assert.That(report.Render(), Does.Contain("report job was refused: Forbidden"));
        await runner.DidNotReceiveWithAnyArgs().RunPendingJobsAsync(default);
    }
}
