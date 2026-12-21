using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Assist;

/// <summary><c>Tcms.Assist</c>'s instruments. Bounded values only: no id, key, token, question or answer.</summary>
internal static class AssistTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Assist");

    /// <summary>In-app assistant credentials issued, by whether they are <c>bound</c> to a project.</summary>
    public static readonly Counter<long> Sessions = Module.Meter.CreateCounter<long>(
        "tcms.assist.sessions", "{session}", "In-app assistant credentials issued, by whether they are bound to a project.");

    /// <summary>Server agent settings written, by <c>change</c>: <c>saved</c> or <c>removed</c>.</summary>
    public static readonly Counter<long> ServerAgentChanges = Module.Meter.CreateCounter<long>(
        "tcms.assist.server_agent.changes", "{change}", "Server agent settings written, by the kind of change.");
}
