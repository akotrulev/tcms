using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// The report's dropped-field list is the preview's, element for element, reason strings included. Ports the Java
/// <c>tracker.imports.ImportReportMatchesPreviewTest</c> (plan 030 Q3).
/// </summary>
[TestFixture]
public sealed class ImportReportMatchesPreviewTests : ImportFixture
{
    private const int SourceIssues = 4;

    private ImportWorld lead = null!;
    private ImportInput run = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMRP", "Import Report", "Leonora Lead", RoleIds.Manager);
        HoldTheStorefront(SourceIssues);
        var target = await Rows.FirstStatusIdAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        run = ImportRequests.Run(lead.ProjectId, target, ImportRequests.Defaults());
    }

    /// <summary>
    /// The run has no label per sprint, which is what the preview assumed: with it on, the <c>Sprint</c> row's sentence changes
    /// and the two lists would differ for a reason that is correct.
    /// </summary>
    private ImportFlow Imports => new(Api.Imports(lead.Session), Cancellation);

    [Test]
    public async Task Should_ReportThePreviewsDroppedFields_When_TheRunCompletes()
    {
        var preview = await Api.Imports(lead.Session).PreviewAsync(ImportRequests.Preview(lead.ProjectId), Cancellation);

        var report = await Imports.CompletedAsync(run);

        Assert.Multiple(() =>
        {
            Assert.That(report.DroppedFields, Is.Not.Empty);
            Assert.That(report.DroppedFields, Is.EqualTo(preview.DroppedFields), "one derivation feeds both");
            Assert.That(report.DroppedValueCount, Is.EqualTo(SourceIssues * 3), "values lost, not field types: story points, sprint and the unreleased version each issue names (plan 036 B2)");
        });
    }

    [Test]
    public async Task Should_StoreTheReasonOnTheRow_When_AFieldIsDropped()
    {
        await Imports.CompletedAsync(run);

        Assert.That(
            await Rows.DroppedReasonAsync(lead.CompanyId, "Story Points", Cancellation),
            Is.EqualTo("estimates here are hours; points have no conversion"));
    }
}
