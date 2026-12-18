using Tcms.Execution.Runs;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>The Java <c>ApprovalGatingTest</c>: what proceeding and overriding mean.</summary>
[TestFixture]
public sealed class ApprovalGatingTests
{
    private const string Refusal = "2 cases are not approved: PAY-1, PAY-4";

    [Test]
    public void Should_NeitherRefuseNorOverride_When_TheGateDoesNotFire() =>
        Assert.That(ApprovalGating.Verdict.Proceed, Is.EqualTo(new ApprovalGating.Verdict(null, false)));

    [Test]
    public void Should_RefuseWithTheReason_When_TheCallerMayNotOverride() =>
        Assert.That(ApprovalGating.Verdict.Fired(false, Refusal), Is.EqualTo(new ApprovalGating.Verdict(Refusal, false)));

    [Test]
    public void Should_ProceedAndRecordTheOverride_When_TheCallerMayOverride() =>
        Assert.That(ApprovalGating.Verdict.Fired(true, Refusal), Is.EqualTo(new ApprovalGating.Verdict(null, true)));

    [TestCase(1, "1 of the 3 in this run is not approved: PAY-1.")]
    [TestCase(2, "2 of the 3 in this run are not approved: PAY-1, PAY-2.")]
    public void Should_NameTheCasesAndBothCounts_When_TheGateRefuses(int unapproved, string expected)
    {
        string[] keys = [.. Enumerable.Range(1, unapproved).Select(n => $"PAY-{n}")];

        Assert.That(
            RunCreateService.GateRefusal(keys, 3), Is.EqualTo("This project only runs approved test cases. " + expected));
    }

    [Test]
    public void Should_QuoteFiveKeysAndCountTheRest_When_ManyAreUnapproved()
    {
        string[] keys = [.. Enumerable.Range(1, 7).Select(n => $"PAY-{n}")];

        Assert.That(
            RunCreateService.GateRefusal(keys, 9), Does.EndWith("are not approved: PAY-1, PAY-2, PAY-3, PAY-4, PAY-5 and 2 more."));
    }
}
