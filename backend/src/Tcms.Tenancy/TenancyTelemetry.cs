using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Tenancy;

/// <summary>
/// <c>Tcms.Tenancy</c>'s source and instruments (plan 026 §4, O2). Metrics carry <see cref="TelemetryAttributes.EventType"/>
/// and <see cref="TelemetryAttributes.Outcome"/> only, never a company id; the spans carry the company.
/// </summary>
internal static class TenancyTelemetry
{
    /// <summary>One outbox event's delivery attempt: claim, every handler, settle.</summary>
    public const string OutboxDispatchSpan = "outbox.dispatch";

    /// <summary>One company's run of a job's work, in its own scope.</summary>
    public const string JobCompanySpan = "job.company";

    /// <summary><c>tcms.outbox.failed</c>'s outcome: the row is pending again, another attempt is scheduled.</summary>
    public const string OutcomeRetry = "retry";

    /// <summary>
    /// <c>tcms.outbox.failed</c>'s outcome: no attempt will follow — <c>DEAD</c> (retrying cannot help) or <c>FAILED</c>
    /// (the attempt ceiling). Either way the event waits for an operator (plan 026 D8).
    /// </summary>
    public const string OutcomeDead = "dead";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Tenancy");

    public static readonly Counter<long> OutboxDelivered = Module.Meter.CreateCounter<long>(
        "tcms.outbox.delivered", "{event}", "Outbox events delivered to every handler of their type.");

    public static readonly Counter<long> OutboxFailed = Module.Meter.CreateCounter<long>(
        "tcms.outbox.failed", "{event}", "Outbox delivery attempts that failed, by outcome: retry or dead.");

    public static readonly Counter<long> JobCompanyFailed = Module.Meter.CreateCounter<long>(
        "tcms.job.company.failed", "{company}", "Company runs of a job that failed; the job carried on with the next company.");

    public static ActivitySource Source => Module.Source;
}
