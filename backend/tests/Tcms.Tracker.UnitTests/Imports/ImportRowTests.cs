using Tcms.Http.Contract;
using Tcms.Tracker.Imports;
using ImportDroppedFieldRow = Tcms.Tracker.Persistence.ImportDroppedField;
using ImportRunRow = Tcms.Tracker.Persistence.ImportRun;
using IssueCommentRow = Tcms.Tracker.Persistence.IssueComment;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>The rows an import writes, as the entities' own factories make them.</summary>
[TestFixture]
public sealed class ImportRowTests
{
    private static readonly Guid One = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Two = new("00000000-0000-7000-8000-000000000002");
    private static readonly DateTimeOffset Then = new(2025, 3, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = new(2026, 7, 1, 9, 0, 0, TimeSpan.Zero);

    private static IssueRow Imported(decimal? rank, Guid? stackId = null, Guid? releaseId = null) =>
        IssueRow.Imported(
            One, One, One, "PROJ-9", 1, Two, Two, null, "Title", null, stackId, releaseId, null, null, Two, Then, rank, Now);

    [Test]
    public void Should_KeepTheSourcesKeyAndDate_When_AnIssueIsImported()
    {
        var issue = Imported(rank: 2048);

        Assert.Multiple(() =>
        {
            Assert.That(issue.IssueKey, Is.EqualTo("PROJ-9"));
            Assert.That(issue.Priority, Is.EqualTo("MEDIUM"));
            Assert.That(issue.AcceptanceCriteria, Is.EqualTo("[]"));
            Assert.That(issue.CreatedAt, Is.EqualTo(Then.UtcDateTime));
            Assert.That(issue.StatusEnteredAt, Is.EqualTo(Then.UtcDateTime));
            Assert.That(issue.UpdatedAt, Is.EqualTo(Now.UtcDateTime));
            Assert.That(issue.CreatedBy, Is.EqualTo(Two));
            Assert.That(issue.Rank, Is.EqualTo(2048m));
            Assert.That(issue.LockVersion, Is.Zero);
        });
    }

    [Test]
    public void Should_PlaceTheIssueInTheReleaseAtTheImport_When_ItNamesOne()
    {
        var issue = Imported(rank: null, stackId: Two, releaseId: One);

        Assert.Multiple(() =>
        {
            Assert.That(issue.StackId, Is.EqualTo(Two));
            Assert.That(issue.ReleaseId, Is.EqualTo(One));
            Assert.That(issue.ReleaseIncludedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_LeaveTheIssueOutOfEveryStackAndRelease_When_ItNamesNone()
    {
        var issue = Imported(rank: null);

        Assert.Multiple(() =>
        {
            Assert.That(issue.StackId, Is.Null);
            Assert.That(issue.ReleaseId, Is.Null);
            Assert.That(issue.ReleaseIncludedAt, Is.Null);
        });
    }

    [Test]
    public void Should_LeaveTheRankToTheDatabase_When_TheBacklogOrderIsNotKept() =>
        Assert.That(Imported(rank: null).Rank, Is.EqualTo(default(decimal)));

    [Test]
    public void Should_NameTheSourcesAuthorOnly_When_NobodyMatched()
    {
        var unmatched = IssueCommentRow.Imported(One, One, Two, "body", null, "Ghost", Then);
        var matched = IssueCommentRow.Imported(One, One, Two, "body", Two, "Ann", Then);

        Assert.Multiple(() =>
        {
            Assert.That((unmatched.CreatedBy, unmatched.ExternalAuthor), Is.EqualTo(((Guid?)null, "Ghost")));
            Assert.That((matched.CreatedBy, matched.ExternalAuthor), Is.EqualTo(((Guid?)Two, (string?)null)));
        });
    }

    [Test]
    public void Should_MoveARunFromRunningToCompleted_When_ItsCountsArrive()
    {
        var run = ImportRunRow.Start(
            One, One, Two, "JIRA_CLOUD", "https://site.test", null, "PROJ", true, false, Two, "key", Then);
        var started = (run.Status, run.StatusMapping, run.People, run.FinishedAt);

        run.Complete(new ImportCounts(1, 2, 3, 4, 5), "[1]", "[2]", Now);

        Assert.Multiple(() =>
        {
            Assert.That(started, Is.EqualTo(("RUNNING", "[]", "[]", (DateTime?)null)));
            Assert.That(run.Status, Is.EqualTo("COMPLETED"));
            Assert.That(
                (run.IssuesImported, run.ReleasesCreated, run.CommentsImported, run.LabelsCreated, run.DroppedValueCount),
                Is.EqualTo((1, 2, 3, 4, 5)));
            Assert.That((run.StatusMapping, run.People), Is.EqualTo(("[1]", "[2]")));
            Assert.That(run.FinishedAt, Is.EqualTo(Now.UtcDateTime));
        });
    }

    [Test]
    public void Should_KeepTheSourcesOrder_When_ADroppedFieldIsRecorded()
    {
        var row = ImportDroppedFieldRow.Of(One, One, Two, new DroppedField("option", "Squad", "no custom fields", 6), 3);

        Assert.That(
            (row.ImportRunId, row.FieldName, row.FieldType, row.ValueCount, row.Reason, row.Position),
            Is.EqualTo((Two, "Squad", "option", 6, "no custom fields", 3)));
    }
}
