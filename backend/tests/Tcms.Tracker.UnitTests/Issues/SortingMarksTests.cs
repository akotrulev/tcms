using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;

namespace Tcms.Tracker.UnitTests.Issues;

/// <summary>Plan 040: what a hand write takes, which values end up confirmed or suggested, and what history says.</summary>
[TestFixture]
public sealed class SortingMarksTests
{
    private static readonly Guid Payments = Guid.Parse("0193f000-0000-7000-8000-0000000a2001");
    private static readonly Guid Internal = Guid.Parse("0193f000-0000-7000-8000-0000000a2002");
    private static readonly Guid Retired = Guid.Parse("0193f000-0000-7000-8000-0000000a2003");
    private static readonly Guid Person = Guid.Parse("0193f000-0000-7000-8000-0000000a2004");
    private static readonly Guid Web = Guid.Parse("0193f000-0000-7000-8000-0000000a2005");

    private static readonly SortingVocabulary Vocabulary = new(
        new Dictionary<Guid, string> { [Payments] = "Payments" },
        new Dictionary<Guid, string> { [Internal] = "Internal" });

    private static readonly SortingWrite AllThree = new(true, Payments, true, Internal, true, "Refunds work");

    private static IssueRow Issue(Guid? stackId = null) => IssueRows.Of(
        new IssueEdit("Refunds fail", null, [], Priority.MEDIUM, null, null, null, null, null),
        placement: new IssuePlacement(stackId, null, false));

    private static SortingState State(
        Guid? area = null, Guid? audience = null, Guid? stack = null, string? summary = null, bool confirmed = false) =>
        new(area, confirmed, audience, confirmed, stack, confirmed, summary, confirmed);

    private static SortingWrite Patch(string json)
    {
        var patch = new PatchBody(JsonElement.Parse(json));
        return SortingWrite.OfPatch(patch.As<IssueUpdateBody>(), patch);
    }

    private static IEnumerable<string> ErrorFieldsOf(SortingWrite write) => write.Errors(Vocabulary)?.Keys ?? [];

    [Test]
    public void Should_BeAPersonsWrite_When_ThereIsAUserAndNoToken() =>
        Assert.That(SortingMarks.ByPerson(Person, null), Is.True);

    [Test]
    public void Should_NotBeAPersonsWrite_When_AutomationWrites() =>
        Assert.That(SortingMarks.ByPerson(null, null), Is.False);

    [Test]
    public void Should_NotBeAPersonsWrite_When_ATokenWrites() =>
        Assert.That(
            SortingMarks.ByPerson(Person, new ApiTokenPrincipal(Person, Person, Person, Person, null, "API")),
            Is.False);

    [Test]
    public void Should_SendNothing_When_ACreateNamesNoValue()
    {
        var write = SortingWrite.OfCreate(new IssueBody(
            null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, Summary: "  "));

        Assert.That(write, Is.EqualTo(new SortingWrite(false, null, false, null, false, null)));
    }

    [Test]
    public void Should_SendTheValuesWithTheSummaryTrimmed_When_ACreateNamesThem()
    {
        var write = SortingWrite.OfCreate(new IssueBody(
            null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null,
            Payments, Internal, " Refunds work "));

        Assert.That(write, Is.EqualTo(AllThree));
    }

    [Test]
    public void Should_SendAClear_When_APatchMemberIsNull() =>
        Assert.That(
            Patch("""{"areaId":null,"audienceId":null,"summary":null}"""),
            Is.EqualTo(new SortingWrite(true, null, true, null, true, null)));

    [Test]
    public void Should_SendNothing_When_APatchLeavesTheMembersOut() =>
        Assert.That(Patch("""{"title":"x"}"""), Is.EqualTo(new SortingWrite(false, null, false, null, false, null)));

    [Test]
    public void Should_RefuseNothing_When_TheValuesAreLiveAndTheSummaryHas200Characters() =>
        Assert.That(ErrorFieldsOf(AllThree with { Summary = new string('x', 200) }), Is.Empty);

    [Test]
    public void Should_RefuseAreaId_When_ItIsNotALiveArea() =>
        Assert.That(ErrorFieldsOf(AllThree with { AreaId = Internal }), Is.EqualTo(new[] { "areaId" }));

    [Test]
    public void Should_RefuseAudienceId_When_ItIsNotALiveAudience() =>
        Assert.That(ErrorFieldsOf(AllThree with { AudienceId = Retired }), Is.EqualTo(new[] { "audienceId" }));

    [TestCase(201, "x")]
    [TestCase(1, "one\ntwo")]
    [TestCase(1, "one\u2028two")]
    public void Should_RefuseTheSummary_When_ItIsNotOneShortLine(int repeat, string unit) =>
        Assert.That(
            ErrorFieldsOf(AllThree with { Summary = string.Concat(Enumerable.Repeat(unit, repeat)) }),
            Is.EqualTo(new[] { "summary" }));

    [TestCase(true)]
    [TestCase(false)]
    public void Should_MarkEveryFieldSentAsTheWriterIs_When_Written(bool confirmed)
    {
        var issue = Issue();

        issue.WriteSorting(AllThree, confirmed);

        Assert.That(
            SortingState.Of(issue),
            Is.EqualTo(new SortingState(Payments, confirmed, Internal, confirmed, null, false, "Refunds work", confirmed)));
    }

    [Test]
    public void Should_LeaveEveryFieldAlone_When_NothingIsSent()
    {
        var issue = Issue();
        issue.WriteSorting(AllThree, confirmed: false);

        issue.WriteSorting(new SortingWrite(false, null, false, null, false, null), confirmed: true);

        Assert.That(
            SortingState.Of(issue), Is.EqualTo(new SortingState(Payments, false, Internal, false, null, false, "Refunds work", false)));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Should_UnconfirmTheStack_When_ItChangesWithNobodyNamingIt(bool clears)
    {
        var issue = Issue(Web);
        issue.MarkStack(true);
        Guid? next = clears ? null : Internal;

        issue.Place(new IssuePlacement(next, null, false), null, IssueRows.Filed);

        Assert.That(issue.StackConfirmed, Is.False);
    }

    [Test]
    public void Should_KeepTheStackConfirmed_When_APlacementLeavesTheStack()
    {
        var issue = Issue(Web);
        issue.MarkStack(true);

        issue.Place(new IssuePlacement(Web, null, false), null, IssueRows.Filed);

        Assert.That(issue.StackConfirmed, Is.True);
    }

    [Test]
    public void Should_SuggestEveryUnconfirmedValueThatIsHeld_When_Read() =>
        Assert.That(
            SortingMarks.Suggested(State(Payments, Internal, Web, "Refunds work"), Vocabulary),
            Is.EqualTo(new[] { SortingField.AREA, SortingField.AUDIENCE, SortingField.STACK, SortingField.SUMMARY }));

    [Test]
    public void Should_SuggestNothing_When_EveryValueIsConfirmed() =>
        Assert.That(SortingMarks.Suggested(State(Payments, Internal, Web, "Refunds work", confirmed: true), Vocabulary), Is.Empty);

    [Test]
    public void Should_SuggestNothing_When_EveryValueIsEmpty() =>
        Assert.That(SortingMarks.Suggested(State(), Vocabulary), Is.Empty);

    [Test]
    public void Should_SuggestNothing_When_TheAreaAndAudienceAreRetired() =>
        Assert.That(SortingMarks.Suggested(State(Retired, Retired), Vocabulary), Is.Empty);

    [TestCase(SortingField.AREA, "t f f f")]
    [TestCase(SortingField.AUDIENCE, "f t f f")]
    [TestCase(SortingField.STACK, "f f t f")]
    [TestCase(SortingField.SUMMARY, "f f f t")]
    public void Should_ConfirmOnlyTheSuggestedFields_When_APersonConfirms(SortingField field, string marks)
    {
        var issue = Issue();

        issue.ConfirmSorting([field], Person, IssueRows.Filed);

        var flags = new[] { issue.AreaConfirmed, issue.AudienceConfirmed, issue.StackConfirmed, issue.SummaryConfirmed };
        Assert.That(string.Join(' ', flags.Select(flag => flag ? "t" : "f")), Is.EqualTo(marks));
    }

    [Test]
    public void Should_ChangeNothing_When_NothingIsSuggested()
    {
        var issue = Issue();
        var version = issue.LockVersion;

        var confirmed = issue.ConfirmSorting([], Person, IssueRows.Filed);

        Assert.Multiple(() =>
        {
            Assert.That(confirmed, Is.False);
            Assert.That(issue.LockVersion, Is.EqualTo(version));
        });
    }

    [Test]
    public void Should_NameEachChangedFieldWithItsNewValue_When_HistoryIsWritten()
    {
        var changes = new JsonObject();

        SortingMarks.Record(changes, State(), State(Payments, Internal, summary: "Refunds work"), Vocabulary);

        Assert.That(changes.ToJsonString(), Is.EqualTo("""{"area":"Payments","audience":"Internal","summary":"Refunds work"}"""));
    }

    [Test]
    public void Should_NameAFieldWithNoValue_When_ItIsCleared()
    {
        var changes = new JsonObject();

        SortingMarks.Record(changes, State(audience: Internal), State(), Vocabulary);

        Assert.That(changes.ToJsonString(), Is.EqualTo("""{"audience":null}"""));
    }

    [Test]
    public void Should_NameTheStackMark_When_OnlyTheMarkChanges()
    {
        var changes = new JsonObject();

        SortingMarks.Record(changes, State(stack: Web), State(stack: Web) with { StackConfirmed = true }, Vocabulary);

        Assert.That(changes.ToJsonString(), Is.EqualTo("""{"stackConfirmed":true}"""));
    }

    [Test]
    public void Should_NameNothing_When_NothingChanged()
    {
        var changes = new JsonObject();

        SortingMarks.Record(changes, State(Payments), State(Payments), Vocabulary);

        Assert.That(changes, Is.Empty);
    }

    [Test]
    public void Should_ReadOnlyTheAreaAndAudienceLists_When_BuiltFromAProjectsVocabulary()
    {
        ClassificationDimension List(string key, Guid value) => new(
            ClassificationDimensionAppliesTo.BOTH, ClassificationDimensionCardinality.SINGLE, false, value, key, false, key,
            [new ClassificationValue(null, value, key, null, key)]);

        var read = SortingVocabulary.Of([List("area", Payments), List("audience", Internal), List("test_type", Web)]);

        Assert.Multiple(() =>
        {
            Assert.That(read.Areas.Keys, Is.EqualTo(new[] { Payments }));
            Assert.That(read.Audiences.Keys, Is.EqualTo(new[] { Internal }));
        });
    }
}
