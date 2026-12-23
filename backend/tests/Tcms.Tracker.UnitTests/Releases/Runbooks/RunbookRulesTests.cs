using Tcms.Tracker.Releases.Runbooks;

namespace Tcms.Tracker.UnitTests.Releases.Runbooks;

/// <summary>Plan 045: what a runbook's notes and one of its tests may say, trimmed before they are measured.</summary>
[TestFixture]
public sealed class RunbookRulesTests
{
    private static readonly Guid Read = new("01900000-0000-7000-8000-0000000000c1");

    private static RunbookTestBody Body(
        string? title = "Late refund",
        string? body = "Day 31.",
        IReadOnlyList<CarriedCheckBody?>? carries = null,
        IReadOnlyList<string?>? caseKeys = null,
        bool? everyRun = null,
        bool? retired = null,
        Guid? replaces = null) =>
        new(title, body, carries, caseKeys, null, everyRun, retired, replaces);

    private static IEnumerable<string>? Refused(RunbookTestBody? body, bool replacing = false) =>
        RunbookRules.TryReadTest(body, replacing, out _, out var refused) ? null : refused.Keys;

    private static TestContent? Accepted(RunbookTestBody body, bool replacing = false) =>
        RunbookRules.TryReadTest(body, replacing, out var content, out _) ? content : null;

    private static IEnumerable<string>? RefusedNotes(RunbookNotesBody? body) =>
        RunbookRules.TryReadNotes(body, out _, out var refused) ? null : refused.Keys;

    [TestCase("  Use the sandbox shop. ", "Use the sandbox shop.")]
    [TestCase("   ", "")]
    public void Should_TrimTheNotes_When_TheyAreRead(string sent, string stored)
    {
        var read = RunbookRules.TryReadNotes(new RunbookNotesBody(sent, Read), out var content, out _);

        Assert.That((read, content?.Body, content?.Replaces), Is.EqualTo((true, stored, (Guid?)Read)));
    }

    [Test]
    public void Should_RefuseTheNotes_When_NoBodyIsSent() => Assert.That(RefusedNotes(null), Is.EqualTo(new[] { "body" }));

    [TestCase(50_000, null)]
    [TestCase(50_001, "body")]
    public void Should_RefuseTheNotes_When_TheyAreOverFiftyThousand(int length, string? field) =>
        Assert.That(RefusedNotes(new RunbookNotesBody(new string('n', length), null))?.Single(), Is.EqualTo(field));

    [Test]
    public void Should_TakeAbsentMembersAsEmptyAndOff_When_OnlyATitleAndBodyAreSent()
    {
        var content = Accepted(Body(" Late refund ", " Day 31. ", replaces: Read));

        Assert.That(content, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That((content!.Title, content.Body), Is.EqualTo(("Late refund", "Day 31.")));
            Assert.That(content.Carries, Is.Empty);
            Assert.That(content.CaseKeys, Is.Empty);
            Assert.That((content.EveryRun, content.Retired, content.StackId, content.Replaces), Is.EqualTo((false, false, (Guid?)null, (Guid?)null)));
        });
    }

    [Test]
    public void Should_KeepTheFlagsAndTheRevision_When_ATestIsReplaced()
    {
        var content = Accepted(Body(everyRun: true, retired: true, replaces: Read), replacing: true);

        Assert.That((content?.EveryRun, content?.Retired, content?.Replaces), Is.EqualTo(((bool?)true, (bool?)true, (Guid?)Read)));
    }

    [Test]
    public void Should_RefuseTheSave_When_AnExistingTestIsSentWithNoRevision() =>
        Assert.That(Refused(Body(), replacing: true), Is.EqualTo(new[] { "replaces" }));

    [Test]
    public void Should_NameEveryMissingMember_When_NoTestIsSent() =>
        Assert.That(Refused(null), Is.EqualTo(new[] { "title", "body" }));

    [TestCase("  ", "title")]
    [TestCase(null, "title")]
    public void Should_RefuseTheTitle_When_ItIsBlank(string? title, string field) =>
        Assert.That(Refused(Body(title))?.Single(), Is.EqualTo(field));

    [TestCase(200, null)]
    [TestCase(201, "title")]
    public void Should_RefuseTheTitle_When_ItIsOverTwoHundred(int length, string? field) =>
        Assert.That(Refused(Body(new string('t', length)))?.Single(), Is.EqualTo(field));

    [TestCase(10_000, null)]
    [TestCase(10_001, "body")]
    public void Should_RefuseTheBody_When_ItIsOverTenThousand(int length, string? field) =>
        Assert.That(Refused(Body(body: new string('b', length)))?.Single(), Is.EqualTo(field));

    [Test]
    public void Should_TakeAnIssueAsAWholeOrByItsCheck_When_CarriesAreRead()
    {
        var content = Accepted(Body(carries:
        [
            new CarriedCheckBody(" PAY-1 ", " fd8f3dcd8c2aaf51 ", " A line. "),
            new CarriedCheckBody("PAY-2", "  ", null),
            new CarriedCheckBody("PAY-3", "747a16eb455f62c6", null),
        ]));

        Assert.That(
            content?.Carries,
            Is.EqualTo(new[]
            {
                new CarryContent("PAY-1", "fd8f3dcd8c2aaf51", "A line."),
                new CarryContent("PAY-2", null, null),
                new CarryContent("PAY-3", "747a16eb455f62c6", null),
            }));
    }

    [TestCase(null, null, null, "carries[0].issueKey")]
    [TestCase(" ", null, null, "carries[0].issueKey")]
    [TestCase("PAY-1", null, "A line.", "carries[0].checkId")]
    public void Should_NameTheCarryAtFault_When_ItNamesNoIssueOrATextWithNoCheck(
        string? key, string? checkId, string? checkText, string field) =>
        Assert.That(Refused(Body(carries: [new CarriedCheckBody(key, checkId, checkText)]))?.Single(), Is.EqualTo(field));

    [TestCase(64, 20_000, null)]
    [TestCase(65, 1, "carries[0].checkId")]
    [TestCase(1, 20_001, "carries[0].checkText")]
    public void Should_RefuseACarry_When_ItsCheckIsOverItsLimit(int id, int text, string? field) =>
        Assert.That(
            Refused(Body(carries: [new CarriedCheckBody("PAY-1", new string('a', id), new string('b', text))]))?.Single(),
            Is.EqualTo(field));

    [Test]
    public void Should_RefuseTheCarry_When_ItIsNull() =>
        Assert.That(Refused(Body(carries: [null]))?.Single(), Is.EqualTo("carries[0].issueKey"));

    [TestCase(50, null)]
    [TestCase(51, "carries")]
    public void Should_RefuseTheCarries_When_ThereAreMoreThanFifty(int count, string? field) =>
        Assert.That(
            Refused(Body(carries: Enumerable.Repeat(new CarriedCheckBody("PAY-1", null, null), count).ToList()))?.Single(),
            Is.EqualTo(field));

    [Test]
    public void Should_NameEachCaseOnce_When_AKeyIsSentTwice() =>
        Assert.That(
            Accepted(Body(caseKeys: [" PAY-TC-1 ", "PAY-TC-2", "PAY-TC-1"]))?.CaseKeys,
            Is.EqualTo(new[] { "PAY-TC-1", "PAY-TC-2" }));

    [TestCase(null)]
    [TestCase(" ")]
    public void Should_RefuseTheCaseKeys_When_OneIsBlank(string? key) =>
        Assert.That(Refused(Body(caseKeys: [key]))?.Single(), Is.EqualTo("caseKeys"));
}
