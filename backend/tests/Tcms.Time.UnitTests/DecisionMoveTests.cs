namespace Tcms.Time.UnitTests;

[TestFixture]
public sealed class DecisionMoveTests
{
    [TestCase("APPROVE", null, "SUBMITTED", typeof(DecisionMove.Approve))]
    [TestCase(" approve ", null, "SUBMITTED", typeof(DecisionMove.Approve))]
    [TestCase("APPROVE", null, "OPEN", typeof(DecisionMove.WrongState))]
    [TestCase("APPROVE", null, "APPROVED", typeof(DecisionMove.WrongState))]
    [TestCase("APPROVE", null, "REJECTED", typeof(DecisionMove.WrongState))]
    [TestCase("REJECT", "fix it", "SUBMITTED", typeof(DecisionMove.Reject))]
    [TestCase("REJECT", "fix it", "OPEN", typeof(DecisionMove.WrongState))]
    [TestCase("WITHDRAW_REJECTION", null, "REJECTED", typeof(DecisionMove.Withdraw))]
    [TestCase("WITHDRAW_REJECTION", null, "SUBMITTED", typeof(DecisionMove.WrongState))]
    public void Should_MoveOnlyFromTheStateTheDecisionReaches_When_OneIsAsked(
        string decision, string? note, string state, Type move) =>
        Assert.That(DecisionMove.Of(new TimesheetDecisionBody(decision, note), state), Is.TypeOf(move));

    [TestCase(null, "note", "decision")]
    [TestCase("", null, "decision")]
    [TestCase("REOPEN", null, "decision")]
    [TestCase("REJECT", null, "note")]
    [TestCase("REJECT", "   ", "note")]
    public void Should_FileTheErrorUnderItsField_When_TheBodyIsWrong(string? decision, string? note, string field)
    {
        // An OPEN period, so that a refusal here is the body's and not the state's.
        var move = DecisionMove.Of(new TimesheetDecisionBody(decision, note), "OPEN");

        Assert.That((move as DecisionMove.Invalid)?.Field, Is.EqualTo(field));
    }

    [Test]
    public void Should_StripTheNote_When_APeriodIsRejected() =>
        Assert.That(
            DecisionMove.Of(new TimesheetDecisionBody("REJECT", "  split Tuesday "), "SUBMITTED"),
            Is.EqualTo(new DecisionMove.Reject("split Tuesday")));
}
