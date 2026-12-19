using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Tracker.Imports;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using IssueTypeEntity = Tcms.Tracker.Persistence.IssueType;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>What a snapshot becomes in one project.</summary>
[TestFixture]
public sealed class ImportWriteRulesTests
{
    private static readonly Guid Company = new("00000000-0000-7000-8000-00000000000c");
    private static readonly Guid Project = new("00000000-0000-7000-8000-00000000000a");
    private static readonly Guid One = new("00000000-0000-7000-8000-000000000001");
    private static readonly Guid Two = new("00000000-0000-7000-8000-000000000002");

    private static SourceIssue Issue(
        string key,
        string type = "Story",
        string? parent = null,
        string? epic = null,
        IReadOnlyList<string>? labels = null,
        IReadOnlyList<string>? versions = null,
        IReadOnlyList<string>? sprints = null) =>
        new(key, type, "New", key, null, parent, epic, null, null, labels ?? [], versions ?? [], sprints ?? [], 0, null, []);

    private static IssueTypeEntity Type(string name, IssueLevel level) =>
        IssueTypeEntity.Create(One, Company, Project, name, level, true, 0);

    [Test]
    public void Should_WriteEpicsThenStoriesThenSubtasks_When_TheSourceMixesThem()
    {
        var types = new Dictionary<string, IssueTypeEntity>(ImportNames.Comparer)
        {
            ["Epic"] = Type("Epic", IssueLevel.EPIC),
            ["Story"] = Type("Story", IssueLevel.STORY),
            ["Sub-task"] = Type("Sub-task", IssueLevel.TASK),
        };

        var ordered = ImportWriteRules.InParentOrder(
            [Issue("A", "Sub-task"), Issue("B", "Unknown"), Issue("C", " epic "), Issue("D")], types);

        Assert.That(ordered.Select(issue => issue.Key), Is.EqualTo(new[] { "C", "B", "D", "A" }));
    }

    [TestCase("P", "E", "P")]
    [TestCase(null, "E", "E")]
    [TestCase("GONE", "E", "E")]
    [TestCase(null, null, null)]
    public void Should_PreferTheParentThenTheEpic_When_TheyAreAlreadyWritten(string? parent, string? epic, string? expected)
    {
        var written = new Dictionary<string, Guid> { ["P"] = One, ["E"] = Two };

        var found = ImportWriteRules.ParentOf(Issue("X", parent: parent, epic: epic), written);

        Assert.That(found, Is.EqualTo(expected is null ? (Guid?)null : written[expected]));
    }

    [Test]
    public void Should_TakeTheFirstVersionThatBecameARelease_When_AnIssueNamesSeveral()
    {
        var releases = new Dictionary<string, Guid>(ImportNames.Comparer) { ["2.0"] = Two };

        Assert.Multiple(() =>
        {
            Assert.That(ImportWriteRules.FirstRelease(Issue("X", versions: ["1.0", " 2.0 "]), releases), Is.EqualTo(Two));
            Assert.That(ImportWriteRules.FirstRelease(Issue("X", versions: ["1.0"]), releases), Is.Null);
            Assert.That(ImportWriteRules.FirstRelease(Issue("X"), releases), Is.Null);
        });
    }

    [TestCase(false, 1)]
    [TestCase(true, 2)]
    public void Should_AddTheSprintsAsLabels_When_EachSprintIsKept(bool labelPerSprint, int expected) =>
        Assert.That(
            ImportWriteRules.LabelNames(Issue("X", labels: ["web"], sprints: ["Sprint 1"]), labelPerSprint).Count(),
            Is.EqualTo(expected));

    [Test]
    public void Should_AssignEachLabelOnceUnderItsStoredName_When_NamesDifferByCaseOrLength()
    {
        var stored = new string('l', 32);
        var ids = new Dictionary<string, Guid>(ImportNames.Comparer) { ["web"] = One, [stored] = Two };

        var assigned = ImportWriteRules.LabelIds(
            Issue("X", labels: ["web", " WEB ", stored + "-and-more", "unknown"]), false, ids);

        Assert.That(assigned, Is.EqualTo(new[] { One, Two }));
    }

    [Test]
    public void Should_ReportEverybody_When_OnlySomeAreMembers()
    {
        var people = ImportWriteRules.People(
            [new("Ann", "ANN@acme.test"), new("Ben", "ben@acme.test"), new("Cay", null)],
            [new MemberByEmail(One, "ann@acme.test", "Ann A.")]);

        Assert.Multiple(() =>
        {
            Assert.That(people.Values.Select(person => person.SourceName), Is.EqualTo(new[] { "Ann", "Ben", "Cay" }));
            Assert.That(people.Values.Select(person => person.Matched), Is.EqualTo(new[] { true, false, false }));
            Assert.That(people["ann@acme.test"].UserName, Is.EqualTo("Ann A."));
            Assert.That(ImportWriteRules.UserOf(" Ann@acme.test ", people), Is.EqualTo(One));
            Assert.That(ImportWriteRules.UserOf("ben@acme.test", people), Is.Null);
            Assert.That(ImportWriteRules.UserOf(null, people), Is.Null);
        });
    }

    [Test]
    public void Should_CountByTargetAndKeepTheSourcesName_When_TwoStatusesShareOne()
    {
        var done = IssueStatusRow.Create(One, Company, Project, "Done", IssueStatusKind.DONE, 0, false);
        var targets = new Dictionary<string, IssueStatusRow>(ImportNames.Comparer) { ["Closed"] = done, ["Resolved"] = done };

        var applied = ImportWriteRules.Applied(
            [new("Closed ", One), new("Resolved", One), new("Gone", Two)], targets, new Dictionary<Guid, int> { [One] = 7 });

        Assert.Multiple(() =>
        {
            Assert.That(applied.Select(line => line.SourceStatusName), Is.EqualTo(new[] { "Closed ", "Resolved" }));
            Assert.That(applied.Select(line => line.IssueCount), Is.EqualTo(new[] { 7, 7 }));
            Assert.That(applied[0].TargetStatusName, Is.EqualTo("Done"));
        });
    }
}
