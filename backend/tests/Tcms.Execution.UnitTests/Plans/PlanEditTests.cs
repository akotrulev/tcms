using Tcms.Execution.Plans;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>The create's rules and the Java's sentences (<c>PlanEdit.java</c>).</summary>
[TestFixture]
public sealed class PlanEditTests
{
    private static readonly Guid Suite = new("00000000-0000-0000-0000-00000000a001");
    private static readonly Guid Case = new("00000000-0000-0000-0000-00000000c001");
    private static readonly Guid Other = new("00000000-0000-0000-0000-00000000c009");

    private static readonly PlanWriteBody Bare = new("Release 4.3", null, null, null, null, null, null, null, null, null, null, null);

    [Test]
    public void Should_TrimAndStoreBlanksAsNull_When_TheRequestIsValid()
    {
        var edit = Valid(Bare with
        {
            Name = "  Release  ",
            Description = "   ",
            MilestoneName = " GA ",
            MilestoneDate = new DateOnly(2026, 9, 1),
            Tags = [" smoke ", "smoke", "", null],
            ScopeText = " in ",
            OutOfScopeText = string.Empty,
        });

        Assert.Multiple(() =>
        {
            Assert.That(edit.Name, Is.EqualTo("Release"));
            Assert.That(edit.Description, Is.Null);
            Assert.That(edit.MilestoneName, Is.EqualTo("GA"));
            Assert.That(edit.MilestoneDate, Is.EqualTo(new DateOnly(2026, 9, 1)));
            Assert.That(edit.Scope.Tags, Is.EqualTo(new[] { "smoke" }));
            Assert.That(edit.ScopeText, Is.EqualTo("in"));
            Assert.That(edit.OutOfScopeText, Is.Null);
            Assert.That(edit.EntryCriteria, Is.Null, "not sent is kept apart from none");
        });
    }

    [Test]
    public void Should_NameEveryField_When_SeveralAreRefused()
    {
        var errors = Errors(Bare with
        {
            Name = " ",
            Description = new string('d', 2001),
            MilestoneName = new string('m', 201),
            ScopeText = new string('s', 20_001),
            OutOfScopeText = new string('o', 20_001),
        });

        Assert.Multiple(() =>
        {
            Assert.That(errors.Keys, Is.EqualTo(new[] { "name", "description", "milestoneName", "scopeText", "outOfScopeText" }));
            Assert.That(errors["name"], Is.EqualTo(new[] { "Enter a plan name." }));
            Assert.That(errors["description"], Is.EqualTo(new[] { "Keep the description under 2000 characters." }));
            Assert.That(errors["milestoneName"], Is.EqualTo(new[] { "Keep the milestone name under 200 characters." }));
            Assert.That(errors["scopeText"], Is.EqualTo(new[] { "Keep this under 20000 characters." }));
        });
    }

    [Test]
    public void Should_RefuseTheName_When_ItIsTooLong() =>
        Assert.That(Errors(Bare with { Name = new string('n', 201) })["name"], Is.EqualTo(new[] { "Keep the name under 200 characters." }));

    [Test]
    public void Should_AskForEveryNamedId_When_SectionsAndArmsNameThem()
    {
        var request = Bare with
        {
            SuiteIds = [Suite, null],
            CaseIds = [Other],
            Sections = [new PlanSectionBody("A", [Case, Case, null], [Suite], null), null, new PlanSectionBody("B", null, null, null)],
        };

        Assert.Multiple(() =>
        {
            Assert.That(PlanEdit.RequestedSuiteIds(request), Is.EqualTo(new[] { Suite }));
            Assert.That(PlanEdit.RequestedCaseIds(request), Is.EqualTo(new[] { Case, Other }));
            Assert.That(PlanEdit.RequestedCaseIds(Bare), Is.Empty);
        });
    }

    [Test]
    public void Should_RefuseTheArm_When_AnIdIsNotLiveInTheProject()
    {
        var errors = Errors(Bare with { SuiteIds = [Suite], Sections = [new PlanSectionBody("A", [Other], null, null)] });

        Assert.Multiple(() =>
        {
            Assert.That(errors["suiteIds"], Is.EqualTo(new[] { "One of the selected suites is not in this project any more." }));
            Assert.That(errors["caseIds"], Is.EqualTo(new[] { "One of the selected cases is not in this project any more." }));
        });
    }

    [Test]
    public void Should_NumberTheAcceptedSections_When_SomeAreRefused()
    {
        var errors = Errors(Bare with
        {
            Sections =
            [
                new PlanSectionBody(" ", null, null, null),
                new PlanSectionBody(new string('s', 201), null, null, null),
                new PlanSectionBody("A", null, null, [new string('t', 61)]),
                new PlanSectionBody("A", null, null, null),
            ],
        });

        Assert.Multiple(() =>
        {
            Assert.That(errors["sections"], Is.EqualTo(new[]
            {
                "Give every section a name.",
                "Keep a section name under 200 characters.",
                "Keep each tag under 60 characters.",
                "Two sections are called 'A'. Give each one its own name.",
            }));
        });
    }

    [Test]
    public void Should_KeepPositionsContiguous_When_ASectionIsNull()
    {
        var edit = Valid(Bare with { Sections = [new PlanSectionBody("A", null, null, null), null, new PlanSectionBody("B", null, null, null)] });

        Assert.That(edit.Scope.Sections.Select(section => section.Position), Is.EqualTo(new[] { 0, 1 }));
    }

    [Test]
    public void Should_CapSectionsTagsAndItems_When_TheyAreTooMany()
    {
        var sections = Errors(Bare with { Sections = [.. Enumerable.Range(0, 101).Select(i => new PlanSectionBody($"s{i}", null, null, null))] });
        var items = Errors(Bare with { Tags = [.. Enumerable.Range(0, 2001).Select(i => $"t{i}")] });
        var tag = Errors(Bare with { Tags = [new string('t', 61)] });

        Assert.Multiple(() =>
        {
            Assert.That(sections["sections"], Is.EqualTo(new[] { "Add at most 100 sections to a plan." }));
            Assert.That(items["suiteIds"], Is.EqualTo(new[] { "Add at most 2000 suites, cases and tags to a plan's scope." }));
            Assert.That(tag["tags"], Is.EqualTo(new[] { "Keep each tag under 60 characters." }));
        });
    }

    [Test]
    public void Should_NormalizeACriterion_When_ItIsValid()
    {
        var edit = Valid(Bare with { EntryCriteria = [new CriterionBody(" coverage ", " >= ", 80, " "), null], ExitCriteria = [] });

        Assert.Multiple(() =>
        {
            Assert.That(edit.EntryCriteria, Is.EqualTo(new[] { new CriterionBody("coverage", ">=", 80, null) }));
            Assert.That(edit.ExitCriteria, Is.Empty);
        });
    }

    [TestCase("vibes", ">=", 1d, null, "'vibes' is not a metric a plan can be gated on. Valid metrics: build_available, cases_approved, coverage, open_critical, pass_rate.")]
    [TestCase(null, ">=", 1d, null, "'null' is not a metric a plan can be gated on. Valid metrics: build_available, cases_approved, coverage, open_critical, pass_rate.")]
    [TestCase("coverage", "~", 1d, null, "'~' is not a comparison this gate can make. Valid operators: >=, >, <=, <, =, !=.")]
    [TestCase("coverage", null, 1d, null, "'null' is not a comparison this gate can make. Valid operators: >=, >, <=, <, =, !=.")]
    [TestCase("coverage", "=", null, null, "Give coverage a number to compare against.")]
    [TestCase("coverage", "=", double.NaN, null, "Give coverage a number to compare against.")]
    [TestCase("coverage", "=", 1d, "long", "Keep a criterion's label under 200 characters.")]
    public void Should_RefuseACriterion_When_APartIsWrong(string? metric, string? op, double? value, string? label, string message)
    {
        var sent = label is null ? null : new string('l', 201);

        var errors = Errors(Bare with { ExitCriteria = [new CriterionBody(metric, op, value, sent)] });

        Assert.That(errors["exitCriteria"], Is.EqualTo(new[] { message }));
    }

    [Test]
    public void Should_CapTheCriteria_When_ThereAreMoreThanFifty()
    {
        var errors = Errors(Bare with { EntryCriteria = [.. Enumerable.Repeat(new CriterionBody("coverage", ">", 1, null), 51)] });

        Assert.That(errors["entryCriteria"], Is.EqualTo(new[] { "Add at most 50 criteria." }));
    }

    private static PlanEdit Valid(PlanWriteBody request)
    {
        var outcome = PlanEdit.ValidateCreate(request, new HashSet<Guid> { Suite }, new HashSet<Guid> { Case });
        Assert.That(outcome, Is.InstanceOf<PlanEdit.Outcome.Valid>());
        return ((PlanEdit.Outcome.Valid)outcome).Edit;
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> Errors(PlanWriteBody request)
    {
        var outcome = PlanEdit.ValidateCreate(request, new HashSet<Guid>(), new HashSet<Guid>());
        Assert.That(outcome, Is.InstanceOf<PlanEdit.Outcome.Invalid>());
        return ((PlanEdit.Outcome.Invalid)outcome).Errors;
    }
}
