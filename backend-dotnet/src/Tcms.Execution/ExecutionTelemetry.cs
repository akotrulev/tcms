using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Execution;

/// <summary>
/// <c>Tcms.Execution</c>'s source (plan 028 §4). Spans carry the company, project and user ids; no name, key, title or body goes
/// into any attribute.
/// </summary>
internal static class ExecutionTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Execution");

    /// <summary>One plan create, from the gate to the commit; tagged with its outcome.</summary>
    public const string PlanCreateSpan = "execution.plan.create";

    public static ActivitySource Source => Module.Source;
}
