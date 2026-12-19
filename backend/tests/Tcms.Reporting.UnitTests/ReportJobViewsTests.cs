using JobRow = Tcms.Reporting.Persistence.ReportJob;
using JobStatus = Tcms.Http.Contract.ReportJobStatus;

namespace Tcms.Reporting.UnitTests;

/// <summary>A queued job as the accept and the poll serve it: the URLs are absent until there is something behind them.</summary>
[TestFixture]
public sealed class ReportJobViewsTests
{
    private static readonly Guid Id = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Project = new("00000000-0000-7000-8000-000000000002");
    private static readonly DateTimeOffset Asked = new(2026, 12, 19, 9, 0, 0, TimeSpan.FromHours(2));

    [Test]
    public void Should_OfferNothingToDownload_When_TheJobIsQueued()
    {
        var job = JobRow.Request(Id, Guid.Empty, Project, null, "run_summary", ReportFormat.MD, "{}", Guid.Empty, null, Asked);

        var view = ReportJobViews.Of(job);

        Assert.Multiple(() =>
        {
            Assert.That(view.JobId, Is.EqualTo(Id));
            Assert.That(view.Type, Is.EqualTo("run_summary"));
            Assert.That(view.Format, Is.EqualTo("MD"));
            Assert.That(view.Status, Is.EqualTo(JobStatus.PENDING));
            Assert.That(view.RequestedAt, Is.EqualTo(Asked));
            Assert.That(view.RequestedAt.Offset, Is.EqualTo(TimeSpan.Zero));
            Assert.That(view.DownloadUrl, Is.Null);
            Assert.That(view.ModelUrl, Is.Null);
            Assert.That(view.Error, Is.Null);
            Assert.That(view.SizeBytes, Is.Null);
        });
    }

    [Test]
    public void Should_ComposeThePollPath_When_Asked() =>
        Assert.That(
            ReportJobViews.JobPath(Project, Id),
            Is.EqualTo($"/api/v1/projects/{Project:D}/reports/jobs/{Id:D}"));
}
