using Tcms.Http.Contract;
using Tcms.Tracker.Releases;

namespace Tcms.Tracker.UnitTests.Releases;

/// <summary>The shape of <c>SmokeTestInput</c> (plan 043).</summary>
[TestFixture]
public sealed class SmokeTestRulesTests
{
    private static IEnumerable<string>? RefusedFields(SmokeTestInputResult? result, string? note) =>
        SmokeTestRules.TryRead(new SmokeTestBody(result, note, null), out _, out var refused) ? null : refused.Keys;

    [TestCase(SmokeTestInputResult.PASS, null)]
    [TestCase(SmokeTestInputResult.PASS, "Fine")]
    [TestCase(SmokeTestInputResult.FAIL, "Login page 500")]
    public void Should_AcceptTheSmokeTest_When_WhatItNeedsIsSaid(SmokeTestInputResult result, string? note) =>
        Assert.That(RefusedFields(result, note), Is.Null);

    [TestCase(null, null, "result")]
    [TestCase(SmokeTestInputResult.FAIL, null, "note")]
    [TestCase(SmokeTestInputResult.FAIL, "   ", "note")]
    public void Should_NameTheMemberAtFault(SmokeTestInputResult? result, string? note, string field) =>
        Assert.That(RefusedFields(result, note), Is.EqualTo(new[] { field }));

    [Test]
    public void Should_NameTheNote_When_ItIsTooLong() =>
        Assert.That(
            RefusedFields(SmokeTestInputResult.PASS, new string('x', TestVerdictRules.MaxNote + 1)),
            Is.EqualTo(new[] { "note" }));

    [Test]
    public void Should_StoreTheNoteTrimmed()
    {
        SmokeTestRules.TryRead(new SmokeTestBody(SmokeTestInputResult.PASS, "  Fine  ", null), out var smoke, out _);

        Assert.That(smoke, Is.EqualTo(new RecordedSmokeTest(SmokeTestResult.PASS, "Fine")));
    }
}
