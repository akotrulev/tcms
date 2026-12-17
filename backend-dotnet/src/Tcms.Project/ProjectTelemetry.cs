using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Project;

/// <summary><c>Tcms.Project</c>'s source (plan 026 §4, B7). Spans carry the company, project and user ids; no names or keys.</summary>
internal static class ProjectTelemetry
{
    /// <summary>One project create, from the gate to the committed project, its seeded defaults and its audit row.</summary>
    public const string CreateSpan = "project.create";

    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Project");

    public static ActivitySource Source => Module.Source;
}
