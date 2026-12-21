using Tcms.IntegrationTests.Acceptance.Board;

namespace Tcms.IntegrationTests.Acceptance.PullRequests;

/// <summary>TD2's W-C and W-C2: Complete's decision table, one row per cell with the cell's literal. Q-12: a cut or closed release under review-to-close waits for a second person first.</summary>
public sealed partial class MergedPullRequestTests
{
    [TestCase("S1", "c1", "Done", "Backend", "1.1.0", true, null)]
    [TestCase("S1", "c2", "Done", "Backend", "1.1.0", true, null)]
    [TestCase("S1", "c3", "In review", "Backend", null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S1", "c4", "In review", "Backend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S1", "c5", "In review", "Backend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S2", "c1", "In review", "Alpha", null, false, "NEEDS_STACK")]
    [TestCase("S2", "c2", "In review", "Alpha", null, false, "NEEDS_STACK")]
    [TestCase("S2", "c3", "In review", "Alpha", null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S2", "c4", "In review", "Alpha", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S2", "c5", "In review", "Alpha", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S3", "c1", "Done", "Frontend", "2.0.0", true, null)]
    [TestCase("S3", "c2", "Done", "Frontend", "2.0.0", true, null)]
    [TestCase("S3", "c3", "In review", "Frontend", null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S3", "c4", "In review", "Frontend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S3", "c5", "In review", "Frontend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S4", "c1", "Done", "Backend", "1.1.0", true, null)]
    [TestCase("S4", "c2", "Done", "Backend", "1.1.0", true, null)]
    [TestCase("S4", "c3", "In review", "Backend", null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S4", "c4", "In review", "Backend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S4", "c5", "In review", "Backend", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S5", "c1", "Done", "Main", "1.0.0", true, null)]
    [TestCase("S5", "c2", "Done", "Main", "1.0.0", true, null)]
    [TestCase("S5", "c3", "In review", "Main", null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S5", "c4", "In review", "Main", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S5", "c5", "In review", "Main", null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S6", "c1", "In review", null, null, false, "NEEDS_STACK")]
    [TestCase("S6", "c2", "In review", null, null, false, "NEEDS_STACK")]
    [TestCase("S6", "c3", "In review", null, null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S6", "c4", "In review", null, null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S6", "c5", "In review", null, null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S7", "c1", "Done", null, null, false, null)]
    [TestCase("S7", "c2", "Done", null, null, false, null)]
    [TestCase("S7", "c3", "In review", null, null, false, "NEEDS_SECOND_PERSON")]
    [TestCase("S7", "c4", "In review", null, null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S7", "c5", "In review", null, null, false, "MOVE_NOT_ALLOWED")]
    [TestCase("S8 cut", "c1", "Done", "Backend", "1.0.0", true, null)]
    [TestCase("S8 cut", "c2", "Done", "Backend", "1.0.0", true, null)]
    [TestCase("S8 cut", "c3", "In review", "Backend", "1.0.0", true, "NEEDS_SECOND_PERSON")]
    [TestCase("S8 cut", "c4", "In review", "Backend", "1.0.0", true, "MOVE_NOT_ALLOWED")]
    [TestCase("S8 cut", "c5", "In review", "Backend", "1.0.0", true, "MOVE_NOT_ALLOWED")]
    [TestCase("S8 closed", "c1", "Done", "Shipped", "3.0.0", true, null)]
    [TestCase("S8 closed", "c2", "Done", "Shipped", "3.0.0", true, null)]
    [TestCase("S8 closed", "c3", "In review", "Shipped", "3.0.0", true, "NEEDS_SECOND_PERSON")]
    [TestCase("S8 closed", "c4", "In review", "Shipped", "3.0.0", true, "MOVE_NOT_ALLOWED")]
    [TestCase("S8 closed", "c5", "In review", "Shipped", "3.0.0", true, "MOVE_NOT_ALLOWED")]
    [Category("AC13"), Category("AC14"), Category("AC15"), Category("AC17"), Category("TP-057"), Category("TP-058"), Category("TP-059"), Category("TP-060"), Category("TP-066"), Category("TP-105"), Category("TP-108"), Category("TC-PRS-036"), Category("Q-12")]
    public async Task Should_LeaveTheCellOfWC_When_AnInReviewIssueIsMergedForASourceAndAGate(
        string source, string gate, string status, string? stack, string? release, bool included, string? waiting)
    {
        var outcome = await Complete.RunAsync(source, gate);

        Assert.That(outcome, Is.EqualTo(new CompleteOutcome(status, stack, release, included, waiting)), $"{source} × {gate}");
    }

    [TestCase("D1", "Done", "Frontend", "2.0.0", true, null)]
    [TestCase("D2", "Done", "Frontend", "2.0.0", true, null)]
    [TestCase("D3", "Done", null, null, false, "NEEDS_STACK")]
    [TestCase("D4", "Done", null, null, false, null)]
    [Category("AC14"), Category("AC15"), Category("TP-062"), Category("TP-095"), Category("TC-PRS-037")]
    public async Task Should_JoinOrWaitAsWC2Says_When_AnIssueDoneOutsideAReleaseIsMerged(
        string row, string status, string? stack, string? release, bool included, string? waiting)
    {
        var outcome = await Complete.RunDoneAsync(row);

        Assert.That(outcome, Is.EqualTo(new CompleteOutcome(status, stack, release, included, waiting)), row);
    }
}
