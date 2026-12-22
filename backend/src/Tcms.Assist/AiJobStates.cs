using System.Linq.Expressions;
using Tcms.Assist.Persistence;
using Tcms.Http.Contract;
using AiJob = Tcms.Assist.Persistence.AiJob;
using ServerAgent = Tcms.Assist.Persistence.ServerAgent;

namespace Tcms.Assist;

/// <summary>
/// How a stored job reads (spec "Job states"). <c>WAITING</c> and its reason are computed here, never stored. A run whose
/// lease has passed reads as what the next claim will make of it.
/// </summary>
internal static class AiJobStates
{
    /// <summary>Why the project's server agent would not start a job now; null when it would.</summary>
    public static AiJobWaitingReason? HoldOf(ServerAgent? agent, long tokensThisMonth) => agent switch
    {
        null => AiJobWaitingReason.NO_SERVER_AGENT,
        { Enabled: false } => AiJobWaitingReason.SERVER_AGENT_OFF,
        { KeyRefusedAt: not null } => AiJobWaitingReason.KEY_REFUSED,
        _ when tokensThisMonth >= agent.MonthlyTokenBudget => AiJobWaitingReason.BUDGET_SPENT,
        _ => null,
    };

    /// <param name="job">The stored row.</param>
    /// <param name="hold">The project's <see cref="HoldOf"/>.</param>
    /// <param name="now">The instant the state is read at.</param>
    public static (AiJobState State, AiJobWaitingReason? Reason) Of(AiJob job, AiJobWaitingReason? hold, DateTimeOffset now)
    {
        var expired = job.Status == AiJobStatus.Running && job.LeaseUntil <= now.UtcDateTime;
        var status = !expired ? job.Status
            : job.Attempts >= AiJobRules.MaxAttempts ? AiJobStatus.Failed
            : AiJobStatus.Pending;
        return status switch
        {
            AiJobStatus.Running => (AiJobState.RUNNING, null),
            AiJobStatus.Done => (AiJobState.DONE, null),
            AiJobStatus.Failed => (AiJobState.FAILED, null),
            AiJobStatus.Cancelled => (AiJobState.CANCELLED, null),
            _ when !job.Unattended => (AiJobState.WAITING, AiJobWaitingReason.NEEDS_A_PERSON),
            _ when hold is null => (AiJobState.QUEUED, null),
            _ => (AiJobState.WAITING, hold),
        };
    }

    /// <summary><see cref="Of"/> as a predicate the database runs: the rows that read <paramref name="state"/>.</summary>
    public static Expression<Func<AiJob, bool>> Reading(AiJobState state, AiJobWaitingReason? hold, DateTimeOffset now)
    {
        var at = now.UtcDateTime;
        var held = hold is not null;
        const int last = AiJobRules.MaxAttempts;
        return state switch
        {
            AiJobState.QUEUED => job => !held && job.Unattended
                && (job.Status == AiJobStatus.Pending
                    || (job.Status == AiJobStatus.Running && job.LeaseUntil <= at && job.Attempts < last)),
            AiJobState.WAITING => job => (held || !job.Unattended)
                && (job.Status == AiJobStatus.Pending
                    || (job.Status == AiJobStatus.Running && job.LeaseUntil <= at && job.Attempts < last)),
            AiJobState.RUNNING => job => job.Status == AiJobStatus.Running && (job.LeaseUntil == null || job.LeaseUntil > at),
            AiJobState.FAILED => job => job.Status == AiJobStatus.Failed
                || (job.Status == AiJobStatus.Running && job.LeaseUntil <= at && job.Attempts >= last),
            AiJobState.DONE => job => job.Status == AiJobStatus.Done,
            AiJobState.CANCELLED => job => job.Status == AiJobStatus.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "Not a shown state."),
        };
    }
}
