using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Server.Verbs;

/// <summary>
/// The source of the host's own operator verbs (plan 033 §6): one span per run, carrying ids, counts and the exit code.
/// Never a slug or an address.
/// </summary>
internal static class OperatorTelemetry
{
    public const string MigrateGherkinSourceSpan = "operator.migrate_gherkin_source";

    /// <summary>The OpenTelemetry process convention's attribute for an exit status.</summary>
    public const string ExitCode = "process.exit.code";

    public static readonly ActivitySource Source = TcmsTelemetry.For("Operator").Source;
}
