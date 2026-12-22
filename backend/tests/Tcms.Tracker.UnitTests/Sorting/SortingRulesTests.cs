using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Sorting;

namespace Tcms.Tracker.UnitTests.Sorting;

/// <summary>The spec's <em>What sorting may write</em>, one row per cell.</summary>
[TestFixture]
public sealed class SortingRulesTests
{
    private static readonly Guid Payments = Guid.Parse("0193f000-0000-7000-8000-0000000b3001");
    private static readonly Guid Internal = Guid.Parse("0193f000-0000-7000-8000-0000000b3002");
    private static readonly Guid Web = Guid.Parse("0193f000-0000-7000-8000-0000000b3003");
    private static readonly Guid Other = Guid.Parse("0193f000-0000-7000-8000-0000000b3004");

    private static readonly SortingVocabulary Vocabulary = new(
        new Dictionary<Guid, string> { [Payments] = "Payments" },
        new Dictionary<Guid, string> { [Internal] = "Internal" });

    private static readonly Dictionary<Guid, string> Stacks = new() { [Web] = "Web" };

    private static readonly SortingState Empty = new(null, false, null, false, null, false, null, false);

    private static readonly SortingState Suggested = new(Payments, false, Internal, false, null, false, "Old", false);

    private static SortingAnswer Answer(string? area = null, string? audience = null, string? stack = null, string? summary = null) =>
        new(area, audience, "ACME-1", null, stack, summary);

    private static SortingDecision Decide(SortingAnswer answer, SortingState state, bool isEpic = false) =>
        SortingRules.Decide(answer, state, Vocabulary, Stacks, isEpic);

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    [TestCase(SortingField.STACK)]
    [TestCase(SortingField.SUMMARY)]
    public void Should_AllowTheField_When_ItIsEmpty(SortingField field) =>
        Assert.That(SortingRules.Refusal(field, Empty, Vocabulary, false), Is.Null);

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    [TestCase(SortingField.SUMMARY)]
    public void Should_AllowTheField_When_ItsValueIsOnlySuggested(SortingField field) =>
        Assert.That(SortingRules.Refusal(field, Suggested, Vocabulary, false), Is.Null);

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    [TestCase(SortingField.SUMMARY)]
    public void Should_RefuseAsConfirmed_When_APersonSetTheValue(SortingField field) =>
        Assert.That(
            SortingRules.Refusal(
                field, new SortingState(Payments, true, Internal, true, null, false, "Kept", true), Vocabulary, false),
            Is.EqualTo(SortingSkipReason.Confirmed));

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    [TestCase(SortingField.STACK)]
    [TestCase(SortingField.SUMMARY)]
    public void Should_RefuseAsConfirmed_When_APersonClearedTheValue(SortingField field) =>
        Assert.That(
            SortingRules.Refusal(field, new SortingState(null, true, null, true, null, true, null, true), Vocabulary, false),
            Is.EqualTo(SortingSkipReason.Confirmed));

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    public void Should_AllowTheField_When_TheConfirmedValueIsRetired(SortingField field) =>
        Assert.That(
            SortingRules.Refusal(field, new SortingState(Other, true, Other, true, null, false, null, false), Vocabulary, false),
            Is.Null);

    [TestCase(true)]
    [TestCase(false)]
    public void Should_RefuseTheStackAsAlreadySet_When_AnyoneSetOne(bool confirmed) =>
        Assert.That(
            SortingRules.Refusal(SortingField.STACK, Empty with { StackId = Web, StackConfirmed = confirmed }, Vocabulary, false),
            Is.EqualTo(SortingSkipReason.AlreadySet));

    [Test]
    public void Should_RefuseTheStackAsEpic_When_TheIssueIsAnEpic() =>
        Assert.That(SortingRules.Refusal(SortingField.STACK, Empty, Vocabulary, true), Is.EqualTo(SortingSkipReason.Epic));

    [Test]
    public void Should_HaveNothingToFill_When_TheIssueIsFrozen() =>
        Assert.That(SortingRules.Fillable(Empty, Vocabulary, false, true), Is.Empty);

    [Test]
    public void Should_FillEverythingButTheStack_When_TheIssueIsAnEpic() =>
        Assert.That(
            SortingRules.Fillable(Empty, Vocabulary, true, false),
            Is.EqualTo(new[] { SortingField.AREA, SortingField.AUDIENCE, SortingField.SUMMARY }));

    [Test]
    public void Should_MissNoValue_When_EveryFieldHoldsASuggestedOne() =>
        Assert.That(SortingRules.IsMissingAValue(Suggested with { StackId = Web }, Vocabulary, false, false), Is.False);

    [TestCase(SortingField.AREA)]
    [TestCase(SortingField.AUDIENCE)]
    [TestCase(SortingField.STACK)]
    [TestCase(SortingField.SUMMARY)]
    public void Should_MissAValue_When_OneFillableFieldIsEmpty(SortingField field)
    {
        var full = Suggested with { StackId = Web };
        var state = field switch
        {
            SortingField.AREA => full with { AreaId = Other },
            SortingField.AUDIENCE => full with { AudienceId = null },
            SortingField.STACK => full with { StackId = null },
            _ => full with { Summary = null },
        };

        Assert.That(SortingRules.IsMissingAValue(state, Vocabulary, false, false), Is.True);
    }

    [Test]
    public void Should_SetEveryNamedValueWithoutCase_When_TheListsHaveThem()
    {
        var decision = Decide(Answer("payments", "INTERNAL", "web", " Works "), Empty);

        Assert.Multiple(() =>
        {
            Assert.That(
                (decision.AreaId, decision.AudienceId, decision.StackId, decision.Summary),
                Is.EqualTo(((Guid?)Payments, (Guid?)Internal, (Guid?)Web, "Works")));
            Assert.That(decision.Set, Has.Count.EqualTo(4));
            Assert.That(decision.Skipped, Is.Empty);
            Assert.That(decision.WritesAnything, Is.True);
        });
    }

    [Test]
    public void Should_ProposeTheName_When_NoLiveAreaMatches()
    {
        var decision = Decide(Answer(" Refunds "), Suggested);

        Assert.Multiple(() =>
        {
            Assert.That(decision.ProposedArea, Is.EqualTo("Refunds"));
            Assert.That(decision.AreaId, Is.Null);
            Assert.That(decision.Set, Is.Empty);
            Assert.That(decision.Skipped, Is.Empty);
            Assert.That(decision.WritesAnything, Is.True);
        });
    }

    [Test]
    public void Should_SkipAsUnknownValue_When_TheAudienceOrStackIsNotInItsList()
    {
        var decision = Decide(Answer(audience: "Everyone", stack: "Mobile"), Empty);

        Assert.That(
            decision.Skipped.Select(skip => (skip.Field, skip.Reason)),
            Is.EqualTo(new (SortingField?, SortingSkipReason)[]
            {
                (SortingField.AUDIENCE, SortingSkipReason.UnknownValue),
                (SortingField.STACK, SortingSkipReason.UnknownValue),
            }));
    }

    [Test]
    public void Should_WriteAndSkipNothing_When_TheAnswerIsBlank()
    {
        var decision = Decide(Answer(" ", "", null, "  "), Empty);

        Assert.Multiple(() =>
        {
            Assert.That(decision.WritesAnything, Is.False);
            Assert.That(decision.Skipped, Is.Empty);
        });
    }

    [Test]
    public void Should_ProposeNothing_When_APersonConfirmedTheArea()
    {
        var decision = Decide(Answer("Refunds", summary: "New"), Empty with { AreaConfirmed = true, SummaryConfirmed = true });

        Assert.Multiple(() =>
        {
            Assert.That(decision.ProposedArea, Is.Null);
            Assert.That(decision.Summary, Is.Null);
            Assert.That(decision.Skipped.Select(skip => skip.Field), Is.EqualTo(new SortingField?[] { SortingField.AREA, SortingField.SUMMARY }));
        });
    }
}
