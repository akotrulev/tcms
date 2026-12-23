using Tcms.Http.Contract;
using Tcms.Tracker.Refinement;

namespace Tcms.Tracker.UnitTests.Refinement;

/// <summary>What of a filing is read and what of it is a field error, and the shape of the jsonb columns.</summary>
[TestFixture]
public sealed class RefinementFilingReadTests
{
    [Test]
    public void Should_TrimEveryTextAndDropTheBlankOnes_When_AFilingIsRead()
    {
        var body = new RefinementInput(
            [" One "],
            [new RefinementIssueInput([" a ", " "], "  ", [" store ", " "], " r ", " Backend ", " Title ", " Sub-task ")],
            [" Q? ", "  "],
            "   ");

        RefinementRules.TryReadFiling(body, out var content, out _);

        Assert.Multiple(() =>
        {
            Assert.That(content?.Summary, Is.Null);
            Assert.That(content?.Questions, Is.EqualTo(new[] { "Q?" }));
            Assert.That(content?.Criteria, Is.EqualTo(new[] { "One" }));
            Assert.That(content?.Issues[0].Criteria, Is.EqualTo(new[] { "a" }));
            Assert.That(content?.Issues[0].Needs, Is.EqualTo(new[] { "store" }));
            Assert.That(
                (content?.Issues[0].Ref, content?.Issues[0].TypeName, content?.Issues[0].Title, content?.Issues[0].StackName),
                Is.EqualTo(("r", "Sub-task", "Title", "Backend")));
            Assert.That(content?.Issues[0].Description, Is.Null);
        });
    }

    [Test]
    public void Should_KeepTheFirstTenQuestions_When_ElevenAreFiled()
    {
        RefinementRules.TryReadFiling(
            new RefinementInput(null, null, Filings.Numbered("Q", 11), null), out var content, out _);

        Assert.That((content?.Questions.Count, content?.Questions[9]), Is.EqualTo((10, "Q 10")));
    }

    [Test]
    public void Should_ReadAnEmptyFiling_When_NothingIsSent()
    {
        var read = RefinementRules.TryReadFiling(new RefinementInput(null, null, null, null), out var content, out _);

        Assert.Multiple(() =>
        {
            Assert.That(read, Is.True);
            Assert.That(content?.Criteria, Is.Empty);
            Assert.That(content?.Issues, Is.Empty);
        });
    }

    [Test]
    public void Should_Refuse_When_ThereIsNoBody() =>
        Assert.That(Refused(null), Is.EqualTo(new[] { "body" }));

    [TestCase(1000, true)]
    [TestCase(1001, false)]
    public void Should_BoundTheSummary(int length, bool accepted) =>
        Assert.That(
            RefinementRules.TryReadFiling(new RefinementInput(null, null, null, Text(length)), out _, out _), Is.EqualTo(accepted));

    [TestCase("   ")]
    [TestCase(null)]
    public void Should_NameTheCriterion_When_ItIsBlank(string? criterion) =>
        Assert.That(Refused(new RefinementInput(["One", criterion!], null, null, null)), Is.EqualTo(new[] { "criteria[1]" }));

    [TestCase(500, true)]
    [TestCase(501, false)]
    public void Should_BoundACriterion(int length, bool accepted) =>
        Assert.That(
            RefinementRules.TryReadFiling(new RefinementInput([Text(length)], null, null, null), out _, out _), Is.EqualTo(accepted));

    [Test]
    public void Should_NameEveryMemberAtFault_When_AnIssueHasNothingInIt() =>
        Assert.That(
            Refused(new RefinementInput(null, [null!], null, null)),
            Is.EqualTo(new[] { "issues[0].typeName", "issues[0].title" }));

    [Test]
    public void Should_NameTheTitleAndTheDescription_When_TheyAreTooLong() =>
        Assert.That(
            Refused(Filing(Text(501), Text(4001), [])),
            Is.EqualTo(new[] { "issues[0].title", "issues[0].description" }));

    [TestCase(8, 1, true)]
    [TestCase(9, 1, false)]
    [TestCase(1, 500, true)]
    [TestCase(1, 501, false)]
    public void Should_BoundAProposedIssuesCriteria(int count, int length, bool accepted)
    {
        var criteria = Enumerable.Repeat(Text(length), count).ToList();

        var read = RefinementRules.TryReadFiling(Filing("Title", null, criteria), out _, out _);

        Assert.That(read, Is.EqualTo(accepted));
    }

    [Test]
    public void Should_AcceptTitleAndDescription_When_TheyAreAtTheirLimits() =>
        Assert.That(RefinementRules.TryReadFiling(Filing(Text(500), Text(4000), []), out _, out _), Is.True);

    [Test]
    public void Should_ReadBackTheStoredNeeds_When_TheyNameAnItemOrAChild()
    {
        var item = new Guid("00000000-0000-0000-0000-000000000007");

        var stored = RefinementColumns.ToJson([new StoredNeed(item, null), new StoredNeed(null, "PAY-3")]);

        Assert.Multiple(() =>
        {
            Assert.That(
                stored, Is.EqualTo("[{\"itemId\":\"00000000-0000-0000-0000-000000000007\"},{\"issueKey\":\"PAY-3\"}]"));
            Assert.That(
                RefinementColumns.Needs(stored),
                Is.EqualTo(new[] { new StoredNeed(item, null), new StoredNeed(null, "PAY-3") }));
        });
    }

    [Test]
    public void Should_ReadBackTheStoredTexts() =>
        Assert.That(RefinementColumns.Texts(RefinementColumns.ToJson(["a", "b"])), Is.EqualTo(new[] { "a", "b" }));

    private static string Text(int length) => new('x', length);

    private static RefinementInput Filing(string title, string? description, IReadOnlyList<string> criteria) =>
        new(null, [new RefinementIssueInput(criteria, description, null, null, null, title, "Sub-task")], null, null);

    private static IEnumerable<string> Refused(RefinementInput? body)
    {
        RefinementRules.TryReadFiling(body, out _, out var refused);
        return refused?.Keys ?? [];
    }
}
