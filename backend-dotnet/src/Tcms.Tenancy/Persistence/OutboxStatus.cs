namespace Tcms.Tenancy.Persistence;

/// <summary>
/// The values of <c>outbox.status</c> — the Java <c>OutboxStatus</c>. Constants rather than an enum, because the
/// scaffolded column is a <c>string</c> and an enum would need a template rule and a re-scaffold (plan 025 B5).
/// </summary>
public static class OutboxStatus
{
    /// <summary>Waiting, or leased for an attempt — a claim never changes the status (see <see cref="OutboxEntry.TryClaim"/>).</summary>
    public const string Pending = "PENDING";

    /// <summary>Delivered to every handler. Terminal.</summary>
    public const string Sent = "SENT";

    /// <summary>The attempt ceiling was reached against something that might stop happening. Replayable.</summary>
    public const string Failed = "FAILED";

    /// <summary>Retrying cannot help: no handler claims the type, or the payload is unreadable. Terminal.</summary>
    public const string Dead = "DEAD";
}
