using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>The depth rule and the rest of <c>IssueEdit</c>. Ports the Java <c>tracker.IssueEditTest</c>.</summary>
[TestFixture]
public sealed class IssueEditTests
{
    private static readonly IssueTypeRow Epic = Type("Epic", IssueLevel.EPIC);
    private static readonly IssueTypeRow Story = Type("Story", IssueLevel.STORY);
    private static readonly IssueTypeRow Bug = Type("Bug", IssueLevel.STORY);
    private static readonly IssueTypeRow QuickTask = Type("Task", IssueLevel.STORY);
    private static readonly IssueTypeRow SubTask = Type("Sub-task", IssueLevel.TASK);

    private static readonly UuidV7IdGenerator Ids = new(TimeProvider.System);

    private static IssueTypeRow Type(string name, IssueLevel level) => new(default, name, level, level != IssueLevel.EPIC);

    private static IssueBody Body(string? title = "A title") =>
        new(default(Guid), default(Guid), title, null, null, null, null, null, null, null, null, null, null, null, null, null);

    private static IssueEdit.Outcome Create(IssueBody body, IssueTypeRow? type, IssueTypeRow? parent = null) =>
        IssueEdit.ValidateCreate(body, type, parent, Ids);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(IssueEdit.Outcome outcome)
    {
        Assert.That(outcome, Is.TypeOf<IssueEdit.Outcome.Invalid>());
        return ((IssueEdit.Outcome.Invalid)outcome).Errors;
    }

    private static IssueEdit EditOf(IssueEdit.Outcome outcome)
    {
        Assert.That(outcome, Is.TypeOf<IssueEdit.Outcome.Valid>());
        return ((IssueEdit.Outcome.Valid)outcome).Edit;
    }

    [Test]
    public void Should_AskForAStoryLevelParent_When_ATaskLevelTypeHasNone() =>
        Assert.That(ErrorsOf(Create(Body(), SubTask))["parentKey"][0], Does.Contain("needs a story-level parent"));

    [Test]
    public void Should_RefuseAParent_When_TheTypeIsAnEpic() =>
        Assert.That(ErrorsOf(Create(Body() with { ParentKey = "ACME-1" }, Epic, Story)).Keys, Is.EqualTo(new[] { "parentKey" }));

    [Test]
    public void Should_Accept_When_AStoryStandsAlone() =>
        Assert.That(Create(Body(), Story), Is.TypeOf<IssueEdit.Outcome.Valid>());

    private static IEnumerable<IssueTypeRow> StoryLevel() => [Story, Bug, QuickTask];

    [TestCaseSource(nameof(StoryLevel))]
    public void Should_SitUnderAnEpic_When_TheTypeIsStoryLevel(object type) =>
        Assert.That(Create(Body() with { ParentKey = "ACME-1" }, (IssueTypeRow)type, Epic), Is.TypeOf<IssueEdit.Outcome.Valid>());

    [TestCaseSource(nameof(StoryLevel))]
    public void Should_HoldASubTask_When_TheTypeIsStoryLevel(object type) =>
        Assert.That(
            Create(Body() with { ParentKey = "ACME-9" }, SubTask, (IssueTypeRow)type), Is.TypeOf<IssueEdit.Outcome.Valid>());

    [Test]
    public void Should_RefuseAParentTwoLevelsAbove_When_ATaskNamesAnEpic() =>
        Assert.That(
            ErrorsOf(Create(Body() with { ParentKey = "ACME-1" }, SubTask, Epic))["parentKey"][0],
            Is.EqualTo("A Sub-task may only sit under a type one level above it, and ACME-1 is a Epic."));

    [Test]
    public void Should_NameTheKey_When_TheParentDoesNotExist() =>
        Assert.That(
            ErrorsOf(Create(Body() with { ParentKey = "ACME-404" }, Story))["parentKey"][0],
            Is.EqualTo("No issue in this project has the key ACME-404."));

    [Test]
    public void Should_RefuseBothEpicDates_When_TheTypeIsNotAnEpic()
    {
        var body = Body() with { StartDate = new DateOnly(2026, 7, 1), TargetDate = new DateOnly(2026, 9, 18) };

        Assert.That(ErrorsOf(Create(body, Story)).Keys, Is.EquivalentTo(new[] { "startDate", "targetDate" }));
    }

    [Test]
    public void Should_RefuseTheTargetDate_When_ItPrecedesTheStart()
    {
        var body = Body() with { StartDate = new DateOnly(2026, 9, 18), TargetDate = new DateOnly(2026, 7, 1) };

        Assert.That(ErrorsOf(Create(body, Epic)).Keys, Is.EqualTo(new[] { "targetDate" }));
    }

    [Test]
    public void Should_RefuseTheEstimate_When_ItIsNegative() =>
        Assert.That(ErrorsOf(Create(Body() with { EstimateHours = -1 }, Story)).Keys, Is.EqualTo(new[] { "estimateHours" }));

    [Test]
    public void Should_Accept_When_TheEstimateIsZero() =>
        Assert.That(Create(Body() with { EstimateHours = 0 }, Story), Is.TypeOf<IssueEdit.Outcome.Valid>());

    [Test]
    public void Should_AskForAType_When_TheIdResolvedToNone() =>
        Assert.That(
            ErrorsOf(Create(Body(), null))["typeId"][0], Is.EqualTo("Choose an issue type from this project's own set."));

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_AskForATitle_When_ItIsAbsentOrBlank(string? title) =>
        Assert.That(ErrorsOf(Create(Body(title), Story))["title"][0], Is.EqualTo("Give the issue a title."));

    [Test]
    public void Should_SayHowLongItWas_When_TheTitleIsOverTheLimit() =>
        Assert.That(
            ErrorsOf(Create(Body(new string('x', 501)), Story))["title"][0],
            Is.EqualTo("A title is at most 500 characters; this one is 501."));

    [Test]
    public void Should_StripTheTextAndDefaultThePriority_When_TheFormLeavesThemLoose()
    {
        var edit = EditOf(Create(Body("  Padded  ") with { Description = "   " }, Story));

        Assert.That((edit.Title, edit.Description, edit.Priority), Is.EqualTo(("Padded", (string?)null, Priority.MEDIUM)));
    }

    [Test]
    public void Should_NumberTheNonBlankCriteria_When_ACreateSendsThem()
    {
        var edit = EditOf(Create(Body() with { AcceptanceCriteria = ["  first ", " ", null, "second"] }, Story));

        Assert.That(
            edit.AcceptanceCriteria.Select(criterion => (criterion.Position, criterion.Text, criterion.Done)),
            Is.EqualTo(new[] { (0, "first", false), (1, "second", false) }));
    }

    [Test]
    public void Should_ApplyTheDepthRuleToTheMergedValues_When_AnUpdateDetachesATask()
    {
        var merged = new IssueEdit("Kept", null, [], Priority.HIGH, null, null, null, null, null);

        var outcome = IssueEdit.ValidateUpdate(merged, SubTask, null, null);

        Assert.That(ErrorsOf(outcome).Keys, Is.EqualTo(new[] { "parentKey" }));
    }
}
