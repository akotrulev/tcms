using System.Globalization;
using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>
/// The client page's table: one row per month the hours were worked and project, newest month first and then by project name. A row
/// names the invoice whose period covers its month — the issued one before a draft, then the latest — and carries an amount only
/// when that invoice is issued and the reader may see money. A draft stores no lines, so it has no amount to show.
/// </summary>
internal static class ClientBillingRows
{
    /// <param name="raised">The client's invoices, latest period first.</param>
    /// <param name="billed">What each issued invoice's stored lines billed per project; empty for a reader without money.</param>
    public static IReadOnlyList<ClientBillingRow> Of(
        IReadOnlyList<ApprovedEntry> approved,
        IReadOnlyList<RaisedInvoice> raised,
        IReadOnlyDictionary<Guid, string> projectNames,
        IReadOnlyDictionary<(Guid InvoiceId, Guid ProjectId), Money> billed) =>
    [
        .. approved
            .GroupBy(entry => (Month: BillingWindows.MonthOf(entry.SpentOn).First, entry.ProjectId))
            .OrderByDescending(cell => cell.Key.Month)
            .ThenBy(cell => projectNames.GetValueOrDefault(cell.Key.ProjectId, string.Empty), StringComparer.Ordinal)
            .Select(cell => Row(cell.Key.Month, cell.Key.ProjectId, cell.Sum(entry => entry.Hours), raised, projectNames, billed)),
    ];

    private static ClientBillingRow Row(
        DateOnly month,
        Guid projectId,
        decimal hours,
        IReadOnlyList<RaisedInvoice> raised,
        IReadOnlyDictionary<Guid, string> projectNames,
        IReadOnlyDictionary<(Guid InvoiceId, Guid ProjectId), Money> billed)
    {
        var last = BillingWindows.MonthOf(month).Last;
        var covering = raised
            .Where(invoice => invoice.PeriodStart <= last && invoice.PeriodEnd >= month)
            .OrderBy(invoice => invoice.Status == nameof(InvoiceStatus.ISSUED) ? 0 : 1)
            .ThenByDescending(invoice => invoice.PeriodStart)
            .FirstOrDefault();
        var amount = covering is null ? null : billed.GetValueOrDefault((covering.Id, projectId));
        return new ClientBillingRow(
            amount is null ? null : BillingViews.Money(amount),
            decimal.ToDouble(hours),
            covering?.Id,
            covering?.Number,
            covering is null ? null : Enum.Parse<InvoiceStatus>(covering.Status),
            month.ToString("MMM yyyy", CultureInfo.InvariantCulture),
            BillingViews.Day(month),
            projectId,
            projectNames[projectId]);
    }
}
