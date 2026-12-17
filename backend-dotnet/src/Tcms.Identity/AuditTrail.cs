namespace Tcms.Identity;

/// <summary>What an audit trail read came to — the Java <c>GateResult</c> over <see cref="AuditEventPage"/>.</summary>
internal abstract record AuditTrail
{
    private AuditTrail()
    {
    }

    /// <summary>The project is absent, another company's, or one the caller cannot see — one bodiless 404 (§6t).</summary>
    public sealed record Unreachable : AuditTrail;

    /// <summary>Visible, and the trail's permission is not held: 403, never an empty page that reads as "nothing happened".</summary>
    public sealed record Denied : AuditTrail;

    public sealed record Allowed(AuditEventPage Page) : AuditTrail;
}
