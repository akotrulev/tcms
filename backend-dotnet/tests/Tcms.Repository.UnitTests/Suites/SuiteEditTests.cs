using Tcms.Repository.Suites;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// The one validation a suite create and a rename share. Ported from the Java <c>SuiteEdit</c>; the endpoint tests
/// (<c>SuiteWriteEndpointTests</c>) pin the same rules over HTTP, so the day they diverge is a failing test.
/// </summary>
[TestFixture]
public sealed class SuiteEditTests
{
    private static readonly Guid CaseA = Guid.Parse("0193f000-0000-7000-8000-00000000c001");
    private static readonly Guid CaseB = Guid.Parse("0193f000-0000-7000-8000-00000000c002");
    private static readonly Guid Login = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly Guid Cleanup = Guid.Parse("0193f000-0000-7000-8000-00000000d002");
    private static readonly Guid Retired = Guid.Parse("0193f000-0000-7000-8000-00000000d003");

    private static SuiteBody Body(
        string? name = "Payments",
        string? description = null,
        IReadOnlyList<string?>? tagRules = null,
        IReadOnlyList<Guid?>? caseIds = null,
        IReadOnlyList<ConditionRefBody?>? preconditions = null,
        IReadOnlyList<ConditionRefBody?>? postconditions = null) =>
        new(name, description, tagRules, caseIds, preconditions, postconditions);

    private static SuiteEdit.Outcome Validate(
        SuiteBody body,
        IReadOnlySet<Guid>? liveCases = null,
        IReadOnlySet<Guid>? acceptable = null,
        IReadOnlyList<Guid>? storedPre = null,
        IReadOnlyList<Guid>? storedPost = null) =>
        SuiteEdit.Validate(body, liveCases ?? new HashSet<Guid>(), acceptable ?? new HashSet<Guid>(), storedPre ?? [], storedPost ?? []);

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(SuiteEdit.Outcome outcome) =>
        ((SuiteEdit.Outcome.Invalid)outcome).Errors;

    private static SuiteEdit EditOf(SuiteEdit.Outcome outcome) => ((SuiteEdit.Outcome.Valid)outcome).Edit;

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_KeyTheErrorOnName_When_TheNameIsBlankOrAbsent(string? name) =>
        Assert.That(ErrorsOf(Validate(Body(name)))["name"], Is.EqualTo(new[] { "Enter a name." }));

    [Test]
    public void Should_RefuseAnOverLongName_When_ItPassesTheCap() =>
        Assert.That(ErrorsOf(Validate(Body(new string('n', 151))))["name"], Is.EqualTo(new[] { "Keep the name under 150 characters." }));

    [Test]
    public void Should_AcceptTheBoundaryAndTrim_When_TheNameIsExactlyTheCap()
    {
        var edit = EditOf(Validate(Body($"  {new string('n', 150)}  ")));

        Assert.That(edit.Name, Has.Length.EqualTo(150));
    }

    [TestCase("  a note  ", "a note")]
    [TestCase("   ", null)]
    [TestCase(null, null)]
    public void Should_StoreABlankDescriptionAsNull_When_ItHasNoText(string? description, string? expected) =>
        Assert.That(EditOf(Validate(Body(description: description))).Description, Is.EqualTo(expected));

    [Test]
    public void Should_LeaveTheListsAlone_When_TheyAreAbsent()
    {
        var edit = EditOf(Validate(Body(), storedPre: [Login], storedPost: [Cleanup]));

        Assert.Multiple(() =>
        {
            Assert.That(edit.TagRules, Is.Null);
            Assert.That(edit.CaseIds, Is.Null);
            Assert.That(edit.PreconditionIds, Is.EqualTo(new[] { Login }));
            Assert.That(edit.PostconditionIds, Is.EqualTo(new[] { Cleanup }));
        });
    }

    [Test]
    public void Should_ClearTheLists_When_TheyAreSentEmpty()
    {
        var edit = EditOf(Validate(Body(tagRules: [], caseIds: [], preconditions: [], postconditions: []), storedPre: [Login]));

        Assert.Multiple(() =>
        {
            Assert.That(edit.TagRules, Is.Empty);
            Assert.That(edit.CaseIds, Is.Empty);
            Assert.That(edit.PreconditionIds, Is.Empty);
        });
    }

    [Test]
    public void Should_TrimDropBlanksAndCollapseDuplicates_When_TagRulesAreSent() =>
        Assert.That(
            EditOf(Validate(Body(tagRules: [" smoke ", "", null, "smoke", "api", "  "]))).TagRules,
            Is.EqualTo(new[] { "smoke", "api" }));

    [Test]
    public void Should_RefuseATagLongerThanATagCanBe_When_TheRuleIsWritten()
    {
        var errors = ErrorsOf(Validate(Body(tagRules: [new string('t', 61), "ok"])));

        Assert.That(errors["tagRules"], Is.EqualTo(new[] { "Keep each tag under 60 characters." }));
    }

    [Test]
    public void Should_KeepCasesInTheProjectOnceEach_When_CaseIdsAreSent() =>
        Assert.That(
            EditOf(Validate(Body(caseIds: [CaseB, null, CaseA, CaseB]), liveCases: new HashSet<Guid> { CaseA, CaseB })).CaseIds,
            Is.EqualTo(new[] { CaseB, CaseA }));

    [Test]
    public void Should_RefuseACaseOutsideTheProject_When_ItIsAdded()
    {
        var errors = ErrorsOf(Validate(Body(caseIds: [CaseA]), liveCases: new HashSet<Guid> { CaseB }));

        Assert.That(errors["caseIds"], Is.EqualTo(new[] { "That case is not in this project." }));
    }

    [Test]
    public void Should_AttachInThePayloadsOrderOnce_When_ConditionsAreNamedTwice()
    {
        var edit = EditOf(Validate(
            Body(preconditions: [new(Cleanup, null), null, new(Login, null), new(Cleanup, null)]),
            acceptable: new HashSet<Guid> { Login, Cleanup }));

        Assert.That(edit.PreconditionIds, Is.EqualTo(new[] { Cleanup, Login }));
    }

    [Test]
    public void Should_RefuseTheSameWordsForEveryCauseOfAnUnofferedCondition_When_ItIsAttached()
    {
        var errors = ErrorsOf(Validate(Body(postconditions: [new(Retired, null)]), acceptable: new HashSet<Guid> { Login }));

        Assert.That(errors["postconditions"], Is.EqualTo(new[] { "That condition is not one this project offers." }));
    }

    [Test]
    public void Should_RefuseAnInlineBodyAndAnEmptyEntry_When_ConditionsAreSent()
    {
        var errors = ErrorsOf(Validate(Body(preconditions: [new(null, ["step"]), new(null, null)])));

        Assert.That(
            errors["preconditions"],
            Is.EqualTo(new[]
            {
                "Attach a condition from the library. Inline conditions are not supported yet.",
                "Choose a condition.",
            }));
    }

    [Test]
    public void Should_ReportEveryFieldInTheOrderItWasFound_When_SeveralAreWrong()
    {
        var errors = ErrorsOf(Validate(Body(name: "", tagRules: [new string('t', 61)], caseIds: [CaseA])));

        Assert.That(errors.Keys, Is.EqualTo(new[] { "name", "tagRules", "caseIds" }));
    }

    [Test]
    public void Should_NameEveryConditionOfBothLists_When_TheLiveLibraryIsResolved()
    {
        var referenced = SuiteEdit.ReferencedConditionIds(
            Body(preconditions: [new(Login, null), null, new(null, ["x"])], postconditions: [new(Cleanup, null), new(Login, null)]));

        Assert.That(referenced, Is.EquivalentTo(new[] { Login, Cleanup }));
    }

    [Test]
    public void Should_NameNothing_When_NeitherListIsSent() =>
        Assert.That(SuiteEdit.ReferencedConditionIds(Body()), Is.Empty);
}
