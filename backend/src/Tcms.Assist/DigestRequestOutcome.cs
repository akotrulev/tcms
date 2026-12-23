namespace Tcms.Assist;

/// <summary>What asking for a digest came to.</summary>
internal abstract record DigestRequestOutcome
{
    private DigestRequestOutcome()
    {
    }

    public sealed record Queued(Guid JobId) : DigestRequestOutcome;

    public sealed record Unreachable : DigestRequestOutcome;

    public sealed record PersonRequired : DigestRequestOutcome;

    public sealed record Denied : DigestRequestOutcome;

    public sealed record BadPeriod : DigestRequestOutcome;

    public sealed record AssistDisabled : DigestRequestOutcome;
}
