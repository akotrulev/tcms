using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Crm;

/// <summary>
/// <c>Tcms.Crm</c>'s source (plan 032 §4). Spans carry the company and user ids and an outcome; no client or contact name, email,
/// phone or note goes into any attribute or log message.
/// </summary>
internal static class CrmTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Crm");

    /// <summary>One client create, from the gate to the save; tagged with its outcome.</summary>
    public const string ClientCreateSpan = "crm.client.create";

    public static ActivitySource Source => Module.Source;
}
