using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Staffing;

/// <summary>
/// <c>Tcms.Staffing</c>'s source and meter (plan 032 §4). Spans carry the company, user and project ids and an outcome; no hour
/// count, name, job title or note goes into any attribute, and no metric carries an id.
/// </summary>
internal static class StaffingTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Staffing");

    /// <summary>One allocation created, amended or removed, from the gate to the commit; tagged with its outcome.</summary>
    public const string AllocationWriteSpan = "staffing.allocation.write";

    /// <summary>One question answered about capacity: the directory, a person, the company, oneself or a project.</summary>
    public const string CapacityReadSpan = "staffing.capacity.read";

    public static ActivitySource Source => Module.Source;

    /// <summary>Allocations refused because the person is already on the project over those days.</summary>
    public static readonly Counter<long> AllocationConflicts = Module.Meter.CreateCounter<long>(
        "tcms.staffing.allocation.conflicts", "{conflict}", "Allocations refused for overlapping one already there.");

    public static Activity? Start(string span, Guid companyId, Guid userId)
    {
        var activity = Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        return activity;
    }

    /// <param name="written">The word for the outcome that did what was asked.</param>
    public static StaffingOutcome<T> Tag<T>(this Activity? activity, StaffingOutcome<T> outcome, string written)
    {
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            StaffingOutcome<T>.Written => written,
            StaffingOutcome<T>.Removed => written,
            StaffingOutcome<T>.Forbidden => "forbidden",
            StaffingOutcome<T>.Missing => "missing",
            StaffingOutcome<T>.Invalid => "invalid",
            StaffingOutcome<T>.Conflict => "overlap",
            StaffingOutcome<T>.Stale => "stale",
            _ => throw new UnreachableException($"A staffing operation answered {outcome.GetType().Name}."),
        });
        return outcome;
    }
}
