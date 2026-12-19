using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// An import run: the source's keys survive it, the two refusals refuse, and a run that fails writes nothing. Ports the Java
/// <c>tracker.imports.ImportRunEndpointTest</c> (plan 030 Q3).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ImportRunEndpointTests : ImportFixture
{
    /// <summary>Enough for a failure to land mid-read; small enough to stay fast.</summary>
    private const int SourceIssues = 6;

    private ImportWorld lead = null!;
    private ImportInput run = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMRN", "Import Run", "Leonora Lead", RoleIds.TestLead);
        HoldTheStorefront(SourceIssues);
        var target = await Rows.FirstStatusIdAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        run = ImportRequests.Run(lead.ProjectId, target, ImportRequests.Defaults());
    }

    private ImportFlow Imports => new(Api.Imports(lead.Session), Cancellation);

    [Test]
    public async Task Should_KeepTheSourceKeyAndCountFromTheProject_When_AnImportCompletes()
    {
        var (accepted, report) = await Imports.RunToTheEndAsync(run);

        var key = await Rows.IssueKeyAtAsync(lead.CompanyId, lead.ProjectId, 1, Cancellation);
        var sequence = await Rows.KeySequenceOfAsync(lead.CompanyId, "PROJ-1", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(accepted.Status, Is.EqualTo(ImportRunStatus.RUNNING), "202 hands back a row to poll");
            Assert.That(key, Is.EqualTo("PROJ-1"), "the source's key, verbatim");
            Assert.That(sequence, Is.EqualTo(1), "key_seq is the project's counter, not the source's number");
            Assert.That(report.Status, Is.EqualTo(ImportRunStatus.COMPLETED), report.FailureReason);
            Assert.That(report.IssuesImported, Is.EqualTo(SourceIssues));
            Assert.That(report.StartedBy?.DisplayName, Is.EqualTo("Leonora Lead"));
        });
    }

    [Test]
    public async Task Should_Answer400NamingTheStatus_When_ASourceStatusHasNoMapping()
    {
        Source.AlsoDefining("Blocked");

        var response = await Api.Imports(lead.Session).StartRawAsync(run, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var runs = await Rows.RunCountAsync(lead.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "statusMapping"), Has.Some.Contains("Blocked"));
            Assert.That(runs, Is.Zero, "nothing was accepted, so nothing is polling");
        });
    }

    [Test]
    public async Task Should_Answer409_When_TheSameSourceProjectIsImportedAgain()
    {
        await Imports.RunToTheEndAsync(run);

        var response = await Api.Imports(lead.Session).StartRawAsync(run, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        Assert.That(
            ApiClient.Deserialize<Problem>(response).Detail,
            Does.Contain("already been imported").And.Contains("PROJ"));
    }

    [Test]
    public async Task Should_EndFailedAndWriteNothing_When_TheSourceGoesAwayMidRead()
    {
        var before = await Snapshots.TakeAsync(lead.CompanyId, Cancellation, "import_run");
        Source.FailAfter(SourceIssues / 2);

        var (_, report) = await Imports.RunToTheEndAsync(run);

        var after = await Snapshots.TakeAsync(lead.CompanyId, Cancellation, "import_run");
        Assert.Multiple(() =>
        {
            Assert.That(report.Status, Is.EqualTo(ImportRunStatus.FAILED));
            Assert.That(report.FailureReason, Does.Contain("the project is unchanged"));
            Assert.That(report.IssuesImported, Is.Zero);
            Assert.That(after, Is.EqualTo(before), "either the whole project arrives or nothing does");
        });
    }
}
