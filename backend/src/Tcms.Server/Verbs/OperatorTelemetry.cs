using System.Diagnostics;
using System.Diagnostics.Metrics;
using Tcms.Http.Telemetry;

namespace Tcms.Server.Verbs;

/// <summary>
/// The source of the host's own operator verbs (plan 033 §6): one span per run, carrying ids, counts and the exit code.
/// Never a slug or an address.
/// </summary>
internal static class OperatorTelemetry
{
    public const string MigrateGherkinSourceSpan = "operator.migrate_gherkin_source";

    public const string SeedDemoDataSpan = "operator.seed_demo_data";

    /// <summary>The OpenTelemetry process convention's attribute for an exit status.</summary>
    public const string ExitCode = "process.exit.code";

    /// <summary>Which kind of fixture element was refused: a <c>DemoElement</c>, never a name or an id.</summary>
    public const string Element = "element";

    public static readonly ActivitySource Source = TcmsTelemetry.For("Operator").Source;

    public static readonly Counter<long> SeedRefusals = TcmsTelemetry.For("Operator").Meter.CreateCounter<long>(
        "tcms.operator.seed.refusals", "{refusal}", "Fixture elements seed-demo-data asked for and was refused");
}
