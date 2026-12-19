using Tcms.Http.Contract;

namespace Tcms.Time;

/// <summary>What a decision body asks of a period in its present state: <c>SUBMITTED → APPROVED | REJECTED</c>, and back.</summary>
internal abstract record DecisionMove
{
    private DecisionMove()
    {
    }

    public sealed record Approve : DecisionMove;

    public sealed record Reject(string Note) : DecisionMove;

    public sealed record Withdraw : DecisionMove;

    public sealed record Invalid(string Field, string Message) : DecisionMove;

    /// <summary>The period is not in a state this decision reaches from.</summary>
    public sealed record WrongState : DecisionMove;

    /// <param name="state">The period's stored state.</param>
    public static DecisionMove Of(TimesheetDecisionBody body, string state) =>
        body.Decision?.Trim().ToUpperInvariant() switch
        {
            nameof(TimesheetDecisionInputDecision.APPROVE) =>
                state == nameof(TimesheetState.SUBMITTED) ? new Approve() : new WrongState(),

            // The note is judged before the state: a rejection is never silent, whatever it is aimed at.
            nameof(TimesheetDecisionInputDecision.REJECT) when string.IsNullOrWhiteSpace(body.Note) => new Invalid(
                "note",
                "Say what has to change. A rejection without a note is a period that came back with no way to know why, and the "
                + "note is what the person sees at the top of the unlocked fortnight."),
            nameof(TimesheetDecisionInputDecision.REJECT) =>
                state == nameof(TimesheetState.SUBMITTED) ? new Reject(body.Note!.Trim()) : new WrongState(),
            nameof(TimesheetDecisionInputDecision.WITHDRAW_REJECTION) =>
                state == nameof(TimesheetState.REJECTED) ? new Withdraw() : new WrongState(),
            _ => new Invalid("decision", "APPROVE, REJECT or WITHDRAW_REJECTION."),
        };
}
