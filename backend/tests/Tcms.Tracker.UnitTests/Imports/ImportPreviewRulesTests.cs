using Tcms.Http.Contract;
using Tcms.Tracker.Imports;
using Tcms.Tracker.Persistence;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Imports;

[TestFixture]
public sealed class ImportPreviewRulesTests
{
    private static readonly IReadOnlyList<IssueType> Types =
    [
        IssueType.Create(First, First, First, "Epic", IssueLevel.EPIC, false, 0),
        IssueType.Create(Second, First, First, "Story", IssueLevel.STORY, true, 1),
        IssueType.Create(Third, First, First, "Chore", IssueLevel.TASK, false, 2),
    ];

    [TestCase("story", false, "Story")]
    [TestCase("Sub-task", true, "Chore")]
    [TestCase("EPIC", false, "Epic")]
    [TestCase("Spike", false, "Story")]
    public void Should_MatchByNameThenByLevel_When_ASourceTypeArrives(string source, bool subtask, string target) =>
        Assert.That(ImportPreviewRules.MatchType(new SourceType(source, subtask, 1), Types).Name, Is.EqualTo(target));

    [Test]
    public void Should_Throw_When_TheProjectHasNoTypeAtThatLevel() =>
        Assert.That(
            () => ImportPreviewRules.MatchType(new SourceType("Bug", false, 1), []),
            Throws.InvalidOperationException.With.Message.Contains("STORY"));

    [TestCase("PROJ-12", "PROJ")]
    [TestCase("4812", "typed")]
    public void Should_TakeThePrefixFromTheKeys_When_TheyHaveOne(string key, string prefix)
    {
        var issue = new SourceIssue(key, "Story", "New", "t", null, null, null, null, null, [], [], [], 0, null, []);

        Assert.That(
            ImportPreviewRules.KeyPrefix(new SourceProjectSnapshot([issue], [], [], [], [], [], 0), "typed"),
            Is.EqualTo(prefix));
    }

    [Test]
    public void Should_BlockInOrderAndNameTenKeys_When_EverythingIsWrong()
    {
        var keys = Enumerable.Range(1, 12).Select(index => $"PROJ-{index}").ToList();

        var blockers = ImportPreviewRules.Blockers(3, 2, keys, alreadyImported: true);

        Assert.Multiple(() =>
        {
            Assert.That(
                blockers.Select(blocker => blocker.Kind),
                Is.EqualTo(new[] { ImportBlockerKind.TOO_MANY_ISSUES, ImportBlockerKind.KEY_COLLISION, ImportBlockerKind.ALREADY_IMPORTED }));
            Assert.That(blockers[0].Detail, Does.Contain("holds 3 issues").And.Contain("at most 2"));
            Assert.That(blockers[1].Detail, Does.StartWith("12 of the source's issue keys"));
            Assert.That(blockers[1].Keys, Is.EqualTo(keys.Take(10)));
            Assert.That(blockers[2].Keys, Is.Empty);
        });
    }

    [Test]
    public void Should_BlockNothing_When_TheReadIsAtTheCapAndNothingCollides() =>
        Assert.That(ImportPreviewRules.Blockers(2, 2, [], alreadyImported: false), Is.Empty);
}
