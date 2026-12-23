namespace Tcms.Assist.Persistence;

public sealed partial class AiJob
{
    internal static AiJob Enqueue(
        Guid id, Guid companyId, Guid projectId, string kind, string title, string input, string? dedupeKey, bool unattended,
        Guid? requestedBy, DateTimeOffset now, Guid? subjectId = null, string? subjectKey = null) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Kind = kind,
            Title = title,
            Input = input,
            DedupeKey = dedupeKey,
            Status = AiJobStatus.Pending,
            Unattended = unattended,
            RequestedBy = requestedBy,
            CreatedAt = now.UtcDateTime,
            NextAttemptAt = now.UtcDateTime,
            SubjectId = subjectId,
            SubjectKey = subjectKey,
        };

    /// <summary>
    /// Starts a run paid by the server agent, or by <paramref name="paidBy"/> when there is one. A server-agent run moves the
    /// job's tokens into this month's budget; a person's run leaves them where they were, so what the agent already spent stays
    /// counted.
    /// </summary>
    internal void Claim(Guid? paidBy, string? provider, string? model, DateTimeOffset now)
    {
        Status = AiJobStatus.Running;
        Payer = paidBy is null ? AiJobPayers.ServerAgent : AiJobPayers.Person;
        PaidBy = paidBy;
        Provider = provider;
        Model = model;
        Attempts++;
        StartedAt = now.UtcDateTime;
        LeaseUntil = (now + AiJobRules.Lease).UtcDateTime;
        if (paidBy is null)
        {
            ServerAgentTokensMonth = AiJobRules.MonthOf(now);
        }

        LockVersion++;
    }

    /// <summary>Adds what a run cost, whatever became of the job.</summary>
    internal void Spend(string? provider, string model, long inputTokens, long outputTokens)
    {
        Provider = provider ?? Provider;
        Model = model;
        InputTokens += inputTokens;
        OutputTokens += outputTokens;
        LockVersion++;
    }

    internal void Succeed(string? summary, DateTimeOffset now)
    {
        ErrorCode = null;
        Summary = summary;
        End(AiJobStatus.Done, now);
    }

    internal void Fail(string? errorCode, string? summary, DateTimeOffset now)
    {
        ErrorCode = errorCode;
        Summary = summary;
        End(AiJobStatus.Failed, now);
    }

    /// <summary>A failure worth another try: back to <c>PENDING</c> after the ladder's delay, or <c>FAILED</c> on the last.</summary>
    internal void Retry(string? errorCode, string? summary, DateTimeOffset now)
    {
        if (Attempts >= AiJobRules.MaxAttempts)
        {
            Fail(errorCode, summary, now);
            return;
        }

        ErrorCode = errorCode;
        Summary = summary;
        Requeue(now + AiJobRules.DelayAfter(Attempts));
    }

    /// <summary>The vendor refused the key: the job did not fail, so the run is not counted against its attempts.</summary>
    internal void ReturnForRefusedKey(string errorCode, DateTimeOffset now)
    {
        ErrorCode = errorCode;
        Attempts = Math.Max(Attempts - 1, 0);
        Requeue(now);
    }

    /// <summary>Ends a run whose lease has passed: it counts as a failed attempt.</summary>
    /// <returns>False when the job holds no expired lease.</returns>
    internal bool Abandon(DateTimeOffset now)
    {
        if (Status != AiJobStatus.Running || LeaseUntil is not { } until || until > now.UtcDateTime)
        {
            return false;
        }

        if (Attempts >= AiJobRules.MaxAttempts)
        {
            Fail(AiJobRules.LeaseExpired, Summary, now);
            return true;
        }

        ErrorCode = AiJobRules.LeaseExpired;
        Requeue(now);
        return true;
    }

    internal bool Cancel(DateTimeOffset now)
    {
        if (Status is not (AiJobStatus.Pending or AiJobStatus.Running))
        {
            return false;
        }

        End(AiJobStatus.Cancelled, now);
        return true;
    }

    /// <summary>A Member's retry of a failed job: the attempts start again, the tokens stay.</summary>
    internal bool Reopen(DateTimeOffset now)
    {
        if (Status != AiJobStatus.Failed)
        {
            return false;
        }

        Attempts = 0;
        ErrorCode = null;
        Summary = null;
        FinishedAt = null;
        Requeue(now);
        return true;
    }

    private void Requeue(DateTimeOffset nextAttemptAt)
    {
        Status = AiJobStatus.Pending;
        NextAttemptAt = nextAttemptAt.UtcDateTime;
        LeaseUntil = null;
        LockVersion++;
    }

    private void End(string status, DateTimeOffset now)
    {
        Status = status;
        FinishedAt = now.UtcDateTime;
        LeaseUntil = null;
        LockVersion++;
    }
}
