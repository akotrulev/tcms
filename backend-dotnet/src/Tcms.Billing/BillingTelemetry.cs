using System.Diagnostics;
using Tcms.Http.Telemetry;

namespace Tcms.Billing;

/// <summary>
/// <c>Tcms.Billing</c>'s source (plan 032 §4). Spans carry the company, user and project ids and an outcome; no amount, rate,
/// currency or hour count goes into any attribute or log message.
/// </summary>
internal static class BillingTelemetry
{
    private static readonly ModuleTelemetry Module = TcmsTelemetry.For("Billing");

    /// <summary>One reading of a project's burn, the one billing path a Test Engineer may call.</summary>
    public const string BudgetBurnSpan = "billing.budget.burn";

    public static ActivitySource Source => Module.Source;
}
