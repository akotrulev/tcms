using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Tcms.Http.Telemetry;

/// <summary>A module's one <see cref="ActivitySource"/> and one <see cref="Meter"/>, both named <c>Tcms.&lt;Module&gt;</c>.</summary>
public sealed record ModuleTelemetry(ActivitySource Source, Meter Meter);
