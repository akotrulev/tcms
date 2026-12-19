namespace Tcms.Auth.Limits;

/// <summary>
/// One admitted or refused attempt (the Java <c>AttemptBackoff.Ticket</c>). An admitted one carries its undo: a later
/// limiter may refuse the request, and an attempt nothing verified must not count against the key it named.
/// </summary>
internal sealed class BackoffTicket<TKey>(AttemptBackoff<TKey> owner, TKey key, BackoffState? before, BackoffState after, RateDecision decision)
    where TKey : notnull
{
    public RateDecision Decision { get; } = decision;

    /// <summary>
    /// Puts the state back as this attempt found it — only if nothing has moved it since; otherwise the count stays one
    /// higher than it should, which errs toward the lock.
    /// </summary>
    public void Release()
    {
        if (Decision.Allowed)
        {
            owner.Restore(key, after, before);
        }
    }
}
