using Tcms.Tracker.Releases.Packs;

namespace Tcms.Tracker.UnitTests.Releases.Packs;

/// <summary>Plan 044 §2: what a sheet entry and a tester note may say, trimmed before they are measured.</summary>
[TestFixture]
public sealed class PackInputTests
{
    private static PackEntryBody Body(
        string? body = "Open the refund list.",
        IReadOnlyList<PackQuestionBody?>? questions = null,
        bool? evidenceOnly = false,
        string? version = null,
        long? lockVersion = null) =>
        new(body, questions ?? [], evidenceOnly, null, version, lockVersion);

    private static IEnumerable<string>? RefusedFields(PackEntryBody? body) =>
        PackRules.TryReadEntry(body, out _, out var refused) ? null : refused.Keys;

    private static EntryContent? Read(PackEntryBody body) =>
        PackRules.TryReadEntry(body, out var content, out _) ? content : null;

    private static IEnumerable<string>? RefusedNoteFields(PackNoteBody? body) =>
        PackRules.TryReadNote(body, out _, out var refused) ? null : refused.Keys;

    [Test]
    public void Should_TrimEveryText_When_AnEntryIsRead()
    {
        var content = Read(Body("  Was: nothing.\n", [new PackQuestionBody(" Which day? ", " The 31st. ")], true, " v1 ", 3));

        Assert.That(content, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(content!.Body, Is.EqualTo("Was: nothing."));
            Assert.That(content.Questions.Select(open => (open.Question, open.Assume)), Is.EqualTo(new[] { ("Which day?", "The 31st.") }));
            Assert.That(content.EvidenceOnly, Is.True);
            Assert.That(content.MaterialVersion, Is.EqualTo("v1"));
            Assert.That(content.LockVersion, Is.EqualTo(3));
        });
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_TakeTheMaterialAsItIs_When_NoVersionIsSent(string? sent) =>
        Assert.That(Read(Body(version: sent))?.MaterialVersion, Is.Null);

    [Test]
    public void Should_NameEveryMissingMember_When_NoBodyIsSent() =>
        Assert.That(RefusedFields(null), Is.EqualTo(new[] { "body", "questions", "evidenceOnly" }));

    [TestCase("  ")]
    [TestCase(null)]
    public void Should_RefuseTheBody_When_ItIsBlank(string? text) =>
        Assert.That(RefusedFields(Body(text)), Is.EqualTo(new[] { "body" }));

    [TestCase(20_000, null)]
    [TestCase(20_001, "body")]
    public void Should_RefuseTheBody_When_ItIsOverTwentyThousand(int length, string? field) =>
        Assert.That(RefusedFields(Body(new string('b', length)))?.Single(), Is.EqualTo(field));

    [TestCase(200, null)]
    [TestCase(201, "materialVersion")]
    public void Should_RefuseTheVersion_When_ItIsNoVersionOfOurs(int length, string? field) =>
        Assert.That(RefusedFields(Body(version: new string('v', length)))?.Single(), Is.EqualTo(field));

    [TestCase(10, null)]
    [TestCase(11, "questions")]
    public void Should_RefuseTheQuestions_When_ThereAreMoreThanTen(int count, string? field) =>
        Assert.That(
            RefusedFields(Body(questions: Enumerable.Repeat(new PackQuestionBody("Q?", "A."), count).ToList()))?.Single(),
            Is.EqualTo(field));

    [TestCase(500, "Q?", null)]
    [TestCase(501, "Q?", "questions[0].assume")]
    [TestCase(0, "Q?", "questions[0].assume")]
    [TestCase(3, " ", "questions[0].question")]
    public void Should_NameTheQuestionAtFault_When_ItIsBlankOrTooLong(int assumed, string question, string? field) =>
        Assert.That(
            RefusedFields(Body(questions: [new PackQuestionBody(question, new string('a', assumed))]))?.Single(), Is.EqualTo(field));

    [Test]
    public void Should_NameBothHalves_When_AQuestionIsNull() =>
        Assert.That(RefusedFields(Body(questions: [null])), Is.EqualTo(new[] { "questions[0].question", "questions[0].assume" }));

    [TestCase("  Use the sandbox shop. ", "Use the sandbox shop.")]
    [TestCase("   ", null)]
    [TestCase(null, null)]
    public void Should_TrimTheNoteAndClearABlankOne_When_ItIsRead(string? sent, string? stored)
    {
        var read = PackRules.TryReadNote(new PackNoteBody(null, 2, sent), out var content, out _);

        Assert.That((read, content?.Part, content?.Note), Is.EqualTo((true, (int?)2, stored)));
    }

    [TestCase(1, 2_000, null)]
    [TestCase(1, 2_001, "note")]
    [TestCase(0, 1, "part")]
    [TestCase(null, 1, "part")]
    public void Should_NameTheNoteMemberAtFault_When_ItIsOutOfRange(int? part, int length, string? field) =>
        Assert.That(RefusedNoteFields(new PackNoteBody(null, part, new string('n', length)))?.Single(), Is.EqualTo(field));

    [Test]
    public void Should_NameThePart_When_NoNoteBodyIsSent() => Assert.That(RefusedNoteFields(null), Is.EqualTo(new[] { "part" }));
}
