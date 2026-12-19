using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// A preview leaves the project byte-identical: the dry run's whole promise. Ports the Java
/// <c>tracker.imports.ImportPreviewWritesNothingTest</c> (plan 030 Q3).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ImportPreviewWritesNothingTests : ImportFixture
{
    /// <summary>Enough issues that a write of one would move a hash; small enough to stay fast.</summary>
    private const int SourceIssues = 6;

    private ImportWorld lead = null!;

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMPV", "Import Preview", "Leonora Lead", RoleIds.TestLead);
        HoldTheStorefront(SourceIssues);
    }

    private Task<ImportPreview> PreviewAsync() =>
        Api.Imports(lead.Session).PreviewAsync(ImportRequests.Preview(lead.ProjectId), Cancellation);

    [Test]
    public async Task Should_LeaveEveryCompanyOwnedTableByteIdentical_When_ASourceIsPreviewed()
    {
        var before = await Snapshots.TakeAsync(lead.CompanyId, Cancellation);

        var preview = await PreviewAsync();

        var after = await Snapshots.TakeAsync(lead.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(preview.Totals.Issues, Is.EqualTo(SourceIssues), "it really did read");
            Assert.That(after, Is.EqualTo(before), "a preview writes nothing");
        });
    }

    [Test]
    public async Task Should_SeeAWrite_When_TheSnapshotIsTakenAroundOne()
    {
        var before = await Snapshots.TakeAsync(lead.CompanyId, Cancellation);

        await Seed.ImportedLabelRowAsync(lead.CompanyId, lead.ProjectId, "written-by-the-fixture", Cancellation);

        Assert.That(await Snapshots.TakeAsync(lead.CompanyId, Cancellation), Is.Not.EqualTo(before));
    }

    [Test]
    public async Task Should_SuggestOnlyAStatusThatMatches_When_TheMappingIsOffered()
    {
        var preview = await PreviewAsync();

        var matched = preview.Statuses.Single(row => row.SourceStatusName == "New");
        var unknown = preview.Statuses.Single(row => row.SourceStatusName == "Awaiting Triage");
        Assert.Multiple(() =>
        {
            Assert.That(matched.Matched, Is.True);
            Assert.That(matched.SuggestedStatusId, Is.Not.Null);
            Assert.That(unknown.Matched, Is.False, "unmapped rather than defaulted into the wrong column");
            Assert.That(unknown.SuggestedStatusId, Is.Null);
        });
    }

    [Test]
    public async Task Should_NameEachDroppedFieldWithItsReason_When_TheSourceHoldsFieldsNothingReads()
    {
        var preview = await PreviewAsync();

        var points = preview.DroppedFields.Single(field => field.Name == "Story Points");
        var squad = preview.DroppedFields.Single(field => field.Name == "Custom: \"Squad\"");
        Assert.Multiple(() =>
        {
            Assert.That(points.Reason, Does.Contain("points have no conversion"));
            Assert.That(points.ValueCount, Is.EqualTo(SourceIssues));
            Assert.That(squad.Reason, Is.EqualTo("no custom fields in this product"));
        });
    }

    [Test]
    public async Task Should_BlockOnTheCollidingKey_When_ASourceKeyAlreadyExistsHere()
    {
        await Seed.IssueRowAsync(lead.CompanyId, lead.ProjectId, "PROJ-1", 9001, "Story", "Already here", null, Cancellation);

        var preview = await PreviewAsync();

        Assert.That(preview.Blockers, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(preview.Blockers[0].Kind, Is.EqualTo(ImportBlockerKind.KEY_COLLISION));
            Assert.That(preview.Blockers[0].Keys, Is.Not.Null.And.Contains("PROJ-1"));
        });
    }
}
