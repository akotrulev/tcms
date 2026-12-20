using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.Tracker.Imports;
using SourceProject = Tcms.Tracker.Imports.SourceProject;

namespace Tcms.IntegrationTests.Acceptance.Stacks;

/// <summary>
/// AC25 of <c>docs/specs/2026-12-20-stacks-and-open-releases-design.md</c> through the existing Jira import path (TP-072–TP-076): a
/// released source version becomes a closed release in the archived stack "Imported", an unreleased one makes no release and its issues
/// arrive with no stack and no release. The old import creates and publishes releases in the project, so every test is red until B2.
/// The test plan's assumptions stand: the names of unreleased versions are listed in the run's <c>droppedFields</c> (OQ1), only Jira brings
/// versions (OQ2), and an issue naming several versions takes the first that became a release (<c>ImportWriteRules.FirstRelease</c>).
/// What a project that already holds a Manager-made "Imported" stack gets is B2's choice (OQ16): the test asserts no failed run, no second
/// stack and no second open release.
/// </summary>
[TestFixture]
public sealed class ImportedReleasesTests : ImportFixture
{
    private ImportWorld lead = null!;
    private Guid target;

    private StackProbe StackRows => new(Postgres.OwnerConnectionString);

    private ImportFlow Imports => new(Api.Imports(lead.Session), Cancellation);

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMRL", "Import Releases", "Leonora Lead", RoleIds.Manager);
        target = await Rows.FirstStatusIdAsync(lead.CompanyId, lead.ProjectId, Cancellation);
    }

    private void HoldWithVersions(string sourceKey, SourceVersion[] versions, params string[][] fixVersionsPerIssue) =>
        Source.Holding(
            new SourceProject(sourceKey, "Versions", fixVersionsPerIssue.Length),
            VersionedSnapshots.Of(sourceKey, versions, fixVersionsPerIssue));

    [Test, Category("AC25"), Category("TP-072")]
    public async Task Should_FileReleasedVersionsAsClosedReleasesInAnArchivedImportedStack_When_JiraIsImported()
    {
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true), new SourceVersion("2.0.0", false)], ["1.4.0"], ["2.0.0"]);

        var report = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        var counts = await StackRows.OpenReleaseCountsAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        var releases = await StackRows.ReleaseLinesAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        var released = await StackRows.PlacementAsync(lead.CompanyId, "JRA-1", Cancellation);
        var importedRelease = await StackRows.ReleaseIdAsync(lead.CompanyId, lead.ProjectId, "1.4.0", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(report.ReleasesCreated, Is.EqualTo(1));
            Assert.That(counts.Single(count => count.Name == "Imported"), Is.EqualTo(new StackOpenCount("Imported", true, 0)));
            Assert.That(releases, Is.EqualTo(new[] { "Imported 1.4.0 CLOSED closed", "Main 1.0.0 OPEN" }));
            Assert.That(importedRelease, Is.Not.Null, "the released version became a release");
            Assert.That(released.ReleaseId, Is.EqualTo(importedRelease), "the closed release holds its issue");
        });
    }

    [Test, Category("AC25"), Category("TP-072")]
    public async Task Should_ReuseTheImportedStackAndNotTripOnATakenVersion_When_AnotherSourceProjectIsImported()
    {
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true)], ["1.4.0"]);
        HoldWithVersions("JRB", [new SourceVersion("1.4.0", true), new SourceVersion("1.5.0", true)], ["1.4.0"], ["1.5.0"]);
        await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        var second = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRB", ImportProvider.JIRA_CLOUD));

        var counts = await StackRows.OpenReleaseCountsAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        var releases = await StackRows.ReleaseLinesAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(second.Status, Is.EqualTo(ImportRunStatus.COMPLETED));
            Assert.That(counts.Count(count => count.Name == "Imported"), Is.EqualTo(1), "one Imported stack");
            Assert.That(releases, Is.EqualTo(new[] { "Imported 1.4.0 CLOSED closed", "Imported 1.5.0 CLOSED closed", "Main 1.0.0 OPEN" }));
        });
    }

    [Test, Category("AC25"), Category("TP-073")]
    public async Task Should_LeaveTheIssuesOfAnUnreleasedVersionWithNoStackAndNoRelease_When_JiraIsImported()
    {
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true), new SourceVersion("2.0.0", false)], ["1.4.0"], ["2.0.0"]);

        await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        var unreleased = await StackRows.PlacementAsync(lead.CompanyId, "JRA-2", Cancellation);
        var releases = await StackRows.ReleaseLinesAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(unreleased.StackId, Is.Null);
            Assert.That(unreleased.ReleaseId, Is.Null);
            Assert.That(releases.Any(line => line.Contains("2.0.0", StringComparison.Ordinal)), Is.False, "no release is made for it");
        });
    }

    [Test, Category("AC25"), Category("TP-074")]
    public async Task Should_ListTheUnreleasedVersionNamesInTheReport_When_JiraIsImported()
    {
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true), new SourceVersion("2.0.0", false)], ["1.4.0"], ["2.0.0"]);

        var report = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        Assert.That(report.DroppedFields.Select(dropped => dropped.Name), Does.Contain("2.0.0"), "OQ1: the report's droppedFields names it");
    }

    [Test, Category("AC25"), Category("TP-075")]
    public async Task Should_CreateNoReleaseAndFailNothing_When_AzureDevOpsBringsNoVersions()
    {
        HoldWithVersions("AZP", [], [], []);

        var report = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "AZP", ImportProvider.AZURE_DEVOPS));

        var releases = await StackRows.ReleaseLinesAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(report.ReleasesCreated, Is.Zero);
            Assert.That(releases, Is.EqualTo(new[] { "Main 1.0.0 OPEN" }));
        });
    }

    [Test, Category("AC25"), Category("TP-076")]
    public async Task Should_TakeTheFirstVersionThatBecameARelease_When_AnIssueNamesAnUnreleasedAndAReleasedOne()
    {
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true), new SourceVersion("2.0.0", false)], ["2.0.0", "1.4.0"]);

        var report = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        var placement = await StackRows.PlacementAsync(lead.CompanyId, "JRA-1", Cancellation);
        var importedRelease = await StackRows.ReleaseIdAsync(lead.CompanyId, lead.ProjectId, "1.4.0", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(placement.ReleaseId, Is.EqualTo(importedRelease));
            Assert.That(report.DroppedFields.Select(dropped => dropped.Name), Does.Contain("2.0.0"), "its unreleased name is still reported");
        });
    }

    [Test, Category("AC25"), Category("TP-076")]
    public async Task Should_FailNothingAndMakeNoSecondStackOrOpenRelease_When_AnImportedStackAlreadyExists()
    {
        var own = await Seed.StackRowAsync(lead.CompanyId, lead.ProjectId, "Imported", 1, null, Cancellation);
        await Seed.OpenReleaseRowAsync(lead.CompanyId, lead.ProjectId, own, "1.0.0", null, Cancellation);
        HoldWithVersions("JRA", [new SourceVersion("1.4.0", true)], ["1.4.0"]);

        var report = await Imports.CompletedAsync(VersionedSnapshots.Run(lead.ProjectId, target, "JRA", ImportProvider.JIRA_CLOUD));

        var counts = await StackRows.OpenReleaseCountsAsync(lead.CompanyId, lead.ProjectId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(report.Status, Is.EqualTo(ImportRunStatus.COMPLETED));
            Assert.That(counts.Count(count => string.Equals(count.Name, "Imported", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(1));
            Assert.That(counts.Select(count => count.OpenReleases), Is.All.LessThanOrEqualTo(1));
        });
    }
}
