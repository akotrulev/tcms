using System.Diagnostics;
using System.Diagnostics.Metrics;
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

    /// <summary>One draft asked for, from the key check to the composed answer; tagged with its outcome.</summary>
    public const string InvoiceDraftSpan = "billing.invoice.draft";

    /// <summary>One issue asked for, both attempts when the first collided; tagged with its outcome.</summary>
    public const string InvoiceIssueSpan = "billing.invoice.issue";

    /// <summary>Set on an issue whose first attempt lost a number or an hour to another and was tried again.</summary>
    public const string RetriedTag = "retried";

    public static ActivitySource Source => Module.Source;

    /// <summary>Invoices issued.</summary>
    public static readonly Counter<long> InvoicesIssued = Module.Meter.CreateCounter<long>(
        "tcms.billing.invoices.issued", "{invoice}", "Invoices issued.");
}
