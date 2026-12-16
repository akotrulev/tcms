namespace Tcms.Tenancy.Persistence;

/// <summary>
/// The Java <c>OutboxEntry</c>'s behaviour: one factory and four named transitions, no setters. A row's status,
/// attempt count and schedule move together inside one method or not at all — an attempt that counts without
/// moving the schedule is a busy loop, and a schedule that moves without the count is a row that never exhausts.
/// </summary>
/// <remarks>
/// <para><c>next_attempt_at</c> is nullable in <c>V1</c> and never null on a <see cref="OutboxStatus.Pending"/> row:
/// <c>outbox_pending_idx</c> is partial on <c>status = 'PENDING'</c> over that column, so "due now" is one
/// comparison with no <c>IS NULL</c> arm. A terminal row clears it and leaves the index.</para>
/// <para>The row is written in the producer's own unit of work (<see cref="Outbox"/>), so the event and the change
/// it announces commit together or neither does.</para>
/// </remarks>
public sealed partial class OutboxEntry
{
    /// <summary>
    /// How much of a failure's message <c>last_error</c> keeps: enough for a person deciding whether to replay. The
    /// stack trace is in the log, correlated with everything else at that instant.
    /// </summary>
    public const int MaxErrorLength = 2000;

    /// <summary>A new event, due at <paramref name="now"/>, in <paramref name="companyId"/> — the caller's scope's company.</summary>
    internal static OutboxEntry Pending(
        Guid id, Guid companyId, string aggregateType, Guid? aggregateId, string eventType, string payload, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            EventType = eventType,
            Payload = payload,
            Status = OutboxStatus.Pending,
            Attempts = 0,
            NextAttemptAt = now.UtcDateTime,
            LastError = null,
            CreatedAt = now.UtcDateTime,
        };

    /// <summary>
    /// Takes the row for one attempt if it is still due at <paramref name="now"/>: counts the attempt and pushes the
    /// next one out by <paramref name="lease"/>. False — and nothing changed — when somebody else holds the lease, or
    /// the row is no longer pending.
    /// </summary>
    /// <remarks>
    /// The status stays <see cref="OutboxStatus.Pending"/> throughout the attempt, so a process that dies between
    /// claim and settle costs one lease, not a row: it becomes due again on its own. That is also why delivery is at
    /// least once. The count moves here rather than on failure, so a payload that kills the process still exhausts.
    /// </remarks>
    internal bool TryClaim(DateTimeOffset now, TimeSpan lease)
    {
        if (Status != OutboxStatus.Pending || NextAttemptAt is not { } due || due > now.UtcDateTime)
        {
            return false;
        }

        Attempts++;
        NextAttemptAt = (now + lease).UtcDateTime;
        return true;
    }

    /// <summary>Delivered. Terminal.</summary>
    internal void Succeeded()
    {
        Status = OutboxStatus.Sent;
        NextAttemptAt = null;
        LastError = null;
    }

    /// <summary>
    /// A handler threw: the next attempt after the options' backoff for this attempt, or <see cref="OutboxStatus.Failed"/>
    /// once the row's own attempt count reaches the ceiling — counted at the claim, so attempts that died with the
    /// process count too.
    /// </summary>
    internal void Failed(DateTimeOffset now, string error, OutboxOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (Attempts >= options.MaxAttempts)
        {
            Stopped(OutboxStatus.Failed, error);
        }
        else
        {
            RetryAt(now + options.BackoffAfter(Attempts), error);
        }
    }

    /// <summary>Failed, and worth another go at <paramref name="nextAttemptAt"/>. Stays pending by design.</summary>
    internal void RetryAt(DateTimeOffset nextAttemptAt, string error)
    {
        Status = OutboxStatus.Pending;
        NextAttemptAt = nextAttemptAt.UtcDateTime;
        LastError = Truncate(error);
    }

    /// <summary>
    /// Done trying: <see cref="OutboxStatus.Failed"/> when the ceiling was reached, <see cref="OutboxStatus.Dead"/> when
    /// retrying cannot help. Leaves the due index.
    /// </summary>
    internal void Stopped(string status, string error)
    {
        if (status is not (OutboxStatus.Failed or OutboxStatus.Dead))
        {
            throw new ArgumentOutOfRangeException(nameof(status), status, "A stopped row is FAILED or DEAD.");
        }

        Status = status;
        NextAttemptAt = null;
        LastError = Truncate(error);
    }

    /// <summary>The envelope a handler receives.</summary>
    internal OutboxMessage ToMessage() => new(CompanyId, AggregateType, AggregateId, EventType, Payload);

    private static string Truncate(string error) =>
        error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
}
