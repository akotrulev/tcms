using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The shape of <c>TestVerdictInput</c> (plan 043): what must be said, and what may not be.</summary>
[TestFixture]
public sealed class TestVerdictRulesTests
{
    private static TestVerdictBody Body(TestVerdictInputResult? result, CheckedSurface? surface, string? note) =>
        new(result, surface, note, null, null);

    private static IEnumerable<string>? RefusedFields(TestVerdictBody? body) =>
        TestVerdictRules.TryRead(body, out _, out var refused) ? null : refused.Keys;

    private static string? StoredNote(string note)
    {
        TestVerdictRules.TryRead(Body(TestVerdictInputResult.PASS, CheckedSurface.SCREEN, note), out var verdict, out _);
        return verdict?.Note;
    }

    [TestCase(TestVerdictInputResult.PASS, CheckedSurface.SCREEN, null)]
    [TestCase(TestVerdictInputResult.PASS, CheckedSurface.API_ONLY, "Looks right")]
    [TestCase(TestVerdictInputResult.FAIL, CheckedSurface.SCREEN, "Receipt total is wrong")]
    [TestCase(TestVerdictInputResult.PASS, CheckedSurface.EVIDENCE, null)]
    [TestCase(TestVerdictInputResult.FAIL, CheckedSurface.EVIDENCE, "No CI run")]
    [TestCase(TestVerdictInputResult.NOT_TESTED, null, "No test account")]
    public void Should_AcceptTheVerdict_When_WhatItNeedsIsSaid(TestVerdictInputResult result, CheckedSurface? surface, string? note) =>
        Assert.That(RefusedFields(Body(result, surface, note)), Is.Null);

    [TestCase(TestVerdictInputResult.PASS, null, null, "checked")]
    [TestCase(TestVerdictInputResult.FAIL, null, "Wrong", "checked")]
    [TestCase(TestVerdictInputResult.FAIL, CheckedSurface.SCREEN, null, "note")]
    [TestCase(TestVerdictInputResult.FAIL, CheckedSurface.SCREEN, "   ", "note")]
    [TestCase(TestVerdictInputResult.NOT_TESTED, null, null, "note")]
    [TestCase(TestVerdictInputResult.NOT_TESTED, CheckedSurface.SCREEN, "No test account", "checked")]
    [TestCase(TestVerdictInputResult.NOT_TESTED, CheckedSurface.EVIDENCE, "Nothing to run", "checked")]
    public void Should_NameTheMemberAtFault_When_TheVerdictSaysTooMuchOrTooLittle(
        TestVerdictInputResult result, CheckedSurface? surface, string? note, string field) =>
        Assert.That(RefusedFields(Body(result, surface, note)), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_NameEvidenceAmongTheChoices_When_NothingIsSaidToHaveBeenChecked()
    {
        TestVerdictRules.TryRead(Body(TestVerdictInputResult.PASS, null, null), out _, out var refused);

        Assert.That(refused?["checked"], Is.EqualTo(new[] { "Say what you checked: the screen, the API only, or evidence only." }));
    }

    [Test]
    public void Should_NameTheResult_When_NoBodyIsSent() => Assert.That(RefusedFields(null), Is.EqualTo(new[] { "result" }));

    [TestCase(20000, false)]
    [TestCase(20001, true)]
    public void Should_RefuseTheNote_When_ItIsLongerThanTwentyThousand(int length, bool refused) =>
        Assert.That(
            RefusedFields(Body(TestVerdictInputResult.PASS, CheckedSurface.SCREEN, new string('n', length))) is not null,
            Is.EqualTo(refused));

    [TestCase("  Refund is doubled \n", "Refund is doubled")]
    [TestCase("   ", null)]
    public void Should_TrimTheNoteAndDropABlankOne_When_TheVerdictIsRead(string sent, string? stored) =>
        Assert.That(StoredNote(sent), Is.EqualTo(stored));
}
