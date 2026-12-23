using Tcms.Http.Contract;
using Tcms.Tracker.Releases.Cases;

namespace Tcms.Tracker.UnitTests.Releases.Cases;

/// <summary>Refusing a suggested case, reading the request and deciding a suggestion (plan 047 §2; TP-045 to TP-051, TP-067).</summary>
[TestFixture]
public sealed class SuggestionRulesTests
{
    private const string Pending = "PENDING";

    private static readonly Guid One = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Two = new("00000000-0000-0000-0000-000000000002");

    private static CaseStanding Standing(Guid id, bool deprecated = false, bool linked = false, string? status = null) =>
        new(id, deprecated, linked, status);

    private static Dictionary<string, CaseStanding> Cases(params (string Key, CaseStanding Standing)[] cases) =>
        cases.ToDictionary(entry => entry.Key, entry => entry.Standing, StringComparer.Ordinal);

    private static SuggestionLine Line(string key) => new(key, "Checks the refund");

    private static IEnumerable<string> Judged(IReadOnlyList<Judgement> judgements) =>
        judgements.Select(judged => $"{judged.Line.CaseKey} {judged.Skipped?.ToString() ?? "added"}");

    private static IEnumerable<string>? RefusedFields(CaseSuggestionsBody? body) =>
        SuggestionRules.TryRead(body, out _, out var refused) ? null : refused.Keys;

    private static CaseSuggestionsBody Body(params CaseSuggestionBody?[] items) => new(items);

    private static CaseSuggestionsBody Body(int count) =>
        new(Enumerable.Range(1, count).Select(number => new CaseSuggestionBody($"TC-{number}", "Checks")).ToList());

    [Test]
    public void Should_AnswerNotFound_When_NoLiveCaseHasTheKey() =>
        Assert.That(SuggestionRules.Refusal(null, 0), Is.EqualTo(ItemsSkipped.NOT_FOUND));

    [TestCase(true, false, null, ItemsSkipped.DEPRECATED)]
    [TestCase(false, true, null, ItemsSkipped.ALREADY_LINKED)]
    [TestCase(false, false, "PENDING", ItemsSkipped.ALREADY_SUGGESTED)]
    [TestCase(false, false, "ACCEPTED", ItemsSkipped.ALREADY_DECIDED)]
    [TestCase(false, false, "REJECTED", ItemsSkipped.ALREADY_DECIDED)]
    public void Should_NameTheReason_When_TheCaseMayNotBeSuggested(
        bool deprecated, bool linked, string? status, ItemsSkipped expected) =>
        Assert.That(SuggestionRules.Refusal(Standing(One, deprecated, linked, status), 0), Is.EqualTo(expected));

    [TestCase(true, true, "PENDING", 20, ItemsSkipped.DEPRECATED)]
    [TestCase(false, true, "PENDING", 20, ItemsSkipped.ALREADY_LINKED)]
    [TestCase(false, false, "PENDING", 20, ItemsSkipped.ALREADY_SUGGESTED)]
    [TestCase(false, false, "REJECTED", 20, ItemsSkipped.ALREADY_DECIDED)]
    public void Should_AnswerTheFirstReason_When_SeveralApply(
        bool deprecated, bool linked, string status, int waiting, ItemsSkipped expected) =>
        Assert.That(SuggestionRules.Refusal(Standing(One, deprecated, linked, status), waiting), Is.EqualTo(expected));

    [TestCase(19, null)]
    [TestCase(20, ItemsSkipped.TOO_MANY)]
    [TestCase(21, ItemsSkipped.TOO_MANY)]
    public void Should_CapTheWaitingSuggestions_When_TheCaseIsOtherwiseFine(int waiting, ItemsSkipped? expected) =>
        Assert.That(SuggestionRules.Refusal(Standing(One), waiting), Is.EqualTo(expected));

    [Test]
    public void Should_AddTheCaseOnce_When_OneRequestNamesItTwice()
    {
        var judged = SuggestionRules.Judge([Line("TC-1"), Line("TC-1")], Cases(("TC-1", Standing(One))), 0);

        Assert.That(Judged(judged), Is.EqualTo(new[] { "TC-1 added", "TC-1 ALREADY_SUGGESTED" }));
    }

    [Test]
    public void Should_FillTheQueueMidRequest_When_OnePlaceIsLeft()
    {
        var cases = Cases(("TC-1", Standing(One)), ("TC-2", Standing(Two)));

        var judged = SuggestionRules.Judge([Line("TC-9"), Line("TC-1"), Line("TC-2")], cases, 19);

        Assert.That(Judged(judged), Is.EqualTo(new[] { "TC-9 NOT_FOUND", "TC-1 added", "TC-2 TOO_MANY" }));
    }

    [Test]
    public void Should_NameTheCaseToAddAlone_When_SomeLinesAreRefused()
    {
        var cases = Cases(("TC-1", Standing(One)), ("TC-2", Standing(Two, linked: true)));

        var judged = SuggestionRules.Judge([Line("TC-2"), Line("TC-1")], cases, 0);

        Assert.That(judged.Select(line => line.CaseId), Is.EqualTo(new Guid?[] { null, One }));
    }

    [Test]
    public void Should_TrimTheReason_When_TheRequestIsRead()
    {
        SuggestionRules.TryRead(Body(new CaseSuggestionBody("TC-1", "  Checks the refund \n")), out var lines, out _);

        Assert.That(lines, Is.EqualTo(new[] { new SuggestionLine("TC-1", "Checks the refund") }));
    }

    [TestCase(1)]
    [TestCase(20)]
    public void Should_AcceptTheRequest_When_ItNamesOneToTwentyCases(int count) =>
        Assert.That(RefusedFields(Body(count)), Is.Null);

    [TestCase(0)]
    [TestCase(21)]
    public void Should_RefuseTheList_When_ItNamesNoneOrMoreThanTwenty(int count) =>
        Assert.That(RefusedFields(Body(count)), Is.EqualTo(new[] { "suggestions" }));

    [Test]
    public void Should_RefuseTheList_When_NoBodyIsSent() =>
        Assert.That(RefusedFields(null), Is.EqualTo(new[] { "suggestions" }));

    [Test]
    public void Should_RefuseTheList_When_TheBodyHasNone() =>
        Assert.That(RefusedFields(new CaseSuggestionsBody(null)), Is.EqualTo(new[] { "suggestions" }));

    [TestCase(1, false)]
    [TestCase(500, false)]
    [TestCase(501, true)]
    public void Should_BoundTheReason_When_TheRequestIsRead(int length, bool refused) =>
        Assert.That(
            RefusedFields(Body(new CaseSuggestionBody("TC-1", new string('r', length)))) is not null, Is.EqualTo(refused));

    [TestCase("TC-1", null, "suggestions[0].reason")]
    [TestCase("TC-1", "   ", "suggestions[0].reason")]
    [TestCase(null, "Checks", "suggestions[0].caseKey")]
    [TestCase(" ", "Checks", "suggestions[0].caseKey")]
    [TestCase("TC-1\0", "Checks", "suggestions[0].caseKey")]
    [TestCase("TC-1", "Che\0cks", "suggestions[0].reason")]
    public void Should_NameTheMemberAtFault_When_ALineSaysTooLittle(string? key, string? reason, string field) =>
        Assert.That(RefusedFields(Body(new CaseSuggestionBody(key, reason))), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_NameBothMembers_When_ALineIsNull() =>
        Assert.That(
            RefusedFields(Body([null])), Is.EquivalentTo(new[] { "suggestions[0].caseKey", "suggestions[0].reason" }));

    [TestCase(Pending, true, SuggestionDecision.Apply)]
    [TestCase(Pending, false, SuggestionDecision.Apply)]
    [TestCase("ACCEPTED", true, SuggestionDecision.Repeat)]
    [TestCase("REJECTED", false, SuggestionDecision.Repeat)]
    [TestCase("ACCEPTED", false, SuggestionDecision.Refuse)]
    [TestCase("REJECTED", true, SuggestionDecision.Refuse)]
    public void Should_DecideOnce_When_ASuggestionIsAnswered(string status, bool accept, object expected) =>
        Assert.That(SuggestionRules.Decide(status, accept), Is.EqualTo(expected));
}
