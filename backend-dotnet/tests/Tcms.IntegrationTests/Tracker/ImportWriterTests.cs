using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// What the one write transaction wrote: one outbox event, the source's backlog order, a repeated label reused, and an
/// unmatched author kept as text. Ports the Java <c>tracker.imports.ImportWriterTest</c> (plan 030 Q3).
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class ImportWriterTests : ImportFixture
{
    /// <summary>Four, so "one event" is told apart from "one per issue" and the ranks are a sequence.</summary>
    private const int SourceIssues = 4;

    private ImportWorld lead = null!;
    private Guid target;

    [SetUp]
    public async Task SeedTheProject()
    {
        lead = await SeedImportProjectAsync("IMWR", "Import Writer", "Leonora Lead", RoleIds.TestLead);
        HoldTheStorefront(SourceIssues);
        target = await Rows.FirstStatusIdAsync(lead.CompanyId, lead.ProjectId, Cancellation);
    }

    private Task<ImportRun> ImportedAsync(ImportOptions options) =>
        new ImportFlow(Api.Imports(lead.Session), Cancellation).CompletedAsync(ImportRequests.Run(lead.ProjectId, target, options));

    [Test]
    public async Task Should_RecordOneIssuesChangedEvent_When_AWholeRunIsWritten()
    {
        await ImportedAsync(ImportRequests.Defaults());

        Assert.That(
            await TrackerRows.IssuesChangedCountAsync(lead.CompanyId, Cancellation),
            Is.EqualTo(1),
            "one for the run: none would leave issue_fact blind, one per issue would be N identical recomputes");
    }

    [Test]
    public async Task Should_RankInTheSourcesBacklogOrder_When_TheOrderIsPreserved()
    {
        await ImportedAsync(ImportRequests.Defaults());

        Assert.That(
            await TrackerRows.RankedKeysAsync(lead.CompanyId, lead.ProjectId, Cancellation),
            Is.EqualTo(new[] { "PROJ-1", "PROJ-2", "PROJ-3", "PROJ-4" }));
    }

    [Test]
    public async Task Should_CreateTheLabelOnceAndAssignItToEveryIssue_When_EveryIssueCarriesIt()
    {
        await ImportedAsync(ImportRequests.Defaults());

        var names = await Rows.LabelNamesAsync(lead.CompanyId, Cancellation);
        var assignments = await Rows.LabelAssignmentCountAsync(lead.CompanyId, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(names, Is.EqualTo(new[] { "imported" }), "a duplicate name is already there, not a failure");
            Assert.That(assignments, Is.EqualTo(SourceIssues));
        });
    }

    [Test]
    public async Task Should_MakeALabelPerSprint_When_TheOptionIsTaken()
    {
        await ImportedAsync(new ImportOptions(true, true));

        Assert.That(
            await Rows.LabelNamesAsync(lead.CompanyId, Cancellation),
            Is.EquivalentTo(new[] { "imported", "Sprint 12" }));
    }

    [Test]
    public async Task Should_KeepTheAuthorAsTextWithNoAccount_When_ACommentAuthorMatchesNobody()
    {
        await ImportedAsync(ImportRequests.Defaults());

        var authors = await Rows.CommentAuthorsAsync(lead.CompanyId, Cancellation);

        Assert.That(authors, Has.Count.EqualTo(SourceIssues));
        Assert.That(authors, Is.All.EqualTo(new CommentAuthor("Someone Else", null)));
    }

    [Test]
    public async Task Should_NameThePersonItDidNotFind_When_TheRunReports()
    {
        var report = await ImportedAsync(ImportRequests.Defaults());

        Assert.That(
            report.People.Select(person => (person.SourceName, person.Matched)),
            Is.EqualTo(new[] { ("Someone Else", false) }));
    }
}
