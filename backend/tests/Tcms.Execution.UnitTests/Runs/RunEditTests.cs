using Tcms.Execution.Runs;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>What a run create refuses before it writes, with the Java <c>RunEdit</c>'s messages.</summary>
[TestFixture]
public sealed class RunEditTests
{
    private const string Nothing = "This run would have nothing to execute. Choose cases, suites or tags that match something, "
        + "or a plan whose scope still has some.";

    private static readonly Guid Case = new("c0000000-0000-4000-8000-000000000001");

    private static RunWriteBody Body(string? name = "Smoke", IReadOnlyList<Guid?>? caseIds = null) =>
        new(name, null, null, null, null, null, null, null, caseIds ?? [Case], null, null, null, null);

    private static RunEdit.Outcome Validate(
        RunWriteBody body,
        IReadOnlyList<Guid>? resolved = null,
        bool planExists = false,
        bool assigneeExists = false,
        IReadOnlyCollection<Guid>? pinnable = null)
    {
        var set = resolved ?? [Case];
        return RunEdit.Validate(
            body, planExists, new HashSet<Guid> { Case }, new HashSet<Guid>(), set, assigneeExists, pinnable ?? [.. set]);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(RunEdit.Outcome outcome) =>
        ((RunEdit.Outcome.Invalid)outcome).Errors;

    [Test]
    public void Should_TrimEveryTextAndBlankTheEmpty_When_TheRequestIsValid()
    {
        var outcome = Validate(Body("  Smoke  ") with
        {
            ReleaseVersion = " 4.3 ",
            ReleaseStack = " Backend ",
            BuildNumber = "   ",
            CommitSha = " abcdef1 ",
            Branch = "main ",
        });

        var edit = ((RunEdit.Outcome.Valid)outcome).Edit;
        Assert.That(
            (edit.Name, edit.ReleaseVersion, edit.ReleaseStack, edit.BuildNumber, edit.CommitSha, edit.Branch),
            Is.EqualTo(("Smoke", "4.3", "Backend", (string?)null, "abcdef1", "main")));
    }

    [TestCase(null, "Enter a run name.")]
    [TestCase("   ", "Enter a run name.")]
    public void Should_AskForAName_When_NoneIsSent(string? name, string message) =>
        Assert.That(Errors(Validate(Body(name)))["name"], Is.EqualTo(new[] { message }));

    [Test]
    public void Should_RefuseEachOverlongText_When_TheyExceedTheirBounds()
    {
        var errors = Errors(Validate(Body(new string('n', 201)) with
        {
            ReleaseVersion = new string('r', 101),
            ReleaseStack = new string('s', 41),
            BuildNumber = new string('b', 101),
            Branch = new string('h', 256),
            Tags = [new string('t', 61)],
        }));

        Assert.That(
            errors.ToDictionary(entry => entry.Key, entry => entry.Value[0]),
            Is.EquivalentTo(new Dictionary<string, string>
            {
                ["name"] = "Keep the name under 200 characters.",
                ["releaseVersion"] = "Keep the release version under 100 characters.",
                ["releaseStack"] = "Keep the stack name under 40 characters.",
                ["buildNumber"] = "Keep the build number under 100 characters.",
                ["branch"] = "Keep the branch name under 255 characters.",
                ["tags"] = "Keep each tag under 60 characters.",
            }));
    }

    [TestCase("main")]
    [TestCase("abc123")]
    [TestCase("abcdefg")]
    public void Should_RefuseTheCommit_When_ItIsNotAGitObjectName(string sha) =>
        Assert.That(Errors(Validate(Body() with { CommitSha = sha })).Keys, Is.EqualTo(new[] { "commitSha" }));

    [Test]
    public void Should_NameEachMissingReference_When_TheyAreNotInTheProject()
    {
        var errors = Errors(Validate(Body(caseIds: [TestIds.Of(101)]) with
        {
            PlanId = TestIds.Of(102),
            AssigneeId = TestIds.Of(103),
            SuiteIds = [TestIds.Of(104)],
        }));

        Assert.That(errors.Keys, Is.EquivalentTo(new[] { "planId", "assigneeId", "caseIds", "suiteIds" }));
    }

    [Test]
    public void Should_Accept_When_ThePlanAndAssigneeExist() =>
        Assert.That(
            Validate(Body() with { PlanId = TestIds.Of(105), AssigneeId = TestIds.Of(106) }, planExists: true, assigneeExists: true),
            Is.InstanceOf<RunEdit.Outcome.Valid>());

    [Test]
    public void Should_PutTheRefusalOnEveryArmUsed_When_TheScopeResolvesToNothing()
    {
        var body = Body() with { SuiteIds = [TestIds.Of(107)], Tags = ["smoke"] };

        var errors = Errors(Validate(body, resolved: []));

        Assert.That(
            errors.Where(entry => entry.Value.Contains(Nothing)).Select(entry => entry.Key),
            Is.EquivalentTo(new[] { "caseIds", "suiteIds", "tags" }));
    }

    [TestCase(true, "planId")]
    [TestCase(false, "caseIds")]
    public void Should_PlaceTheScopeRefusal_When_NoArmIsUsed(bool named, string field)
    {
        var body = Body(caseIds: []) with { PlanId = named ? TestIds.Of(108) : null };

        Assert.That(Errors(Validate(body, resolved: [], planExists: named)).Keys, Is.EqualTo(new[] { field }));
    }

    [Test]
    public void Should_Refuse_When_TheScopeExceedsFiveThousandCases()
    {
        Guid[] resolved = [.. Enumerable.Range(0, 5001).Select(TestIds.Of)];

        Assert.That(
            Errors(Validate(Body(), resolved))["caseIds"],
            Is.EqualTo(new[] { "A run covers at most 5000 cases. Split it, or narrow the scope." }));
    }

    [Test]
    public void Should_Refuse_When_ACaseHasNoVersionToPin() =>
        Assert.That(Errors(Validate(Body(), pinnable: []))["caseIds"][0], Does.StartWith("Some of these cases have no saved version"));

    [Test]
    public void Should_QueryTheTagsItChecks_When_TheyArePaddedRepeatedOrBlank() =>
        Assert.That(RunEdit.TagsOf(Body() with { Tags = [" smoke ", "smoke", " ", null, "Smoke"] }), Is.EqualTo(new[] { "smoke", "Smoke" }));

    [Test]
    public void Should_DropNullsAndRepeats_When_IdsAreRead() =>
        Assert.That(RunEdit.Ids([Case, null, Case]), Is.EqualTo(new[] { Case }));
}
