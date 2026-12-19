using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using InvoiceRow = Tcms.Billing.Persistence.Invoice;
using LineRow = Tcms.Billing.Persistence.InvoiceLine;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>
/// A client's hours and invoices — the Java <c>ClientBillingService</c>. Gated on <c>client:read</c> and not on a money key: an
/// Account Manager owns the relationship and reads the hours, and whether amounts come with them is a second question, asked here
/// once and answered in <c>amountsVisible</c> (019 D-i).
/// </summary>
internal sealed class ClientBillingService(
    TcmsDbContext db,
    IProjectAccess access,
    IClientDirectory clients,
    ApprovedTimeFacts hours,
    TimeProvider time)
{
    private const string ReadClient = "client:read";
    private const string ReadMoney = "billing:read";

    public async Task<BillingOutcome<ClientBillingSummary>> ReadAsync(
        Guid userId, Guid clientId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, ReadClient, cancellationToken))
        {
            return new BillingOutcome<ClientBillingSummary>.Forbidden();
        }

        // A 404 and not an empty summary: a client this company does not have is not a client with no invoices.
        if (!await clients.ExistsInCompanyAsync(clientId, cancellationToken))
        {
            return new BillingOutcome<ClientBillingSummary>.Missing();
        }

        var amountsVisible = await access.CanDoInCompanyAsync(userId, ReadMoney, cancellationToken);
        var projectNames = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => project.ClientId == clientId)
            .ToDictionaryAsync(project => project.Id, project => project.Name, cancellationToken);
        var approved = await hours.ApprovedOnAsync([.. projectNames.Keys], cancellationToken);
        var raised = await db.Set<InvoiceRow>().AsNoTracking()
            .Where(invoice => invoice.ClientId == clientId)
            .OrderByDescending(invoice => invoice.PeriodStart)
            .ThenByDescending(invoice => invoice.CreatedAt)
            .ThenByDescending(invoice => invoice.Id)
            .Select(invoice => new RaisedInvoice(
                invoice.Id, invoice.PeriodStart, invoice.PeriodEnd, invoice.Status, invoice.Number, invoice.Currency, invoice.IssuedAt))
            .ToListAsync(cancellationToken);
        var issued = raised.Where(invoice => invoice.Status == nameof(InvoiceStatus.ISSUED)).ToList();
        var billed = amountsVisible
            ? await BilledAsync(issued, cancellationToken)
            : new Dictionary<(Guid, Guid), Money>();

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        return new BillingOutcome<ClientBillingSummary>.Written(new ClientBillingSummary(
            amountsVisible,
            decimal.ToDouble(approved.Where(entry => BillingWindows.InQuarterToDate(entry.SpentOn, today)).Sum(entry => entry.Hours)),
            decimal.ToDouble(approved.Sum(entry => entry.Hours)),
            issued.Count,
            issued.Max(invoice => invoice.IssuedAt) is { } latest ? BillingViews.Instant(latest) : null,
            ClientBillingRows.Of(approved, raised, projectNames, billed)));
    }

    /// <summary>Read from the stored lines, never recomputed: this is what was sent.</summary>
    private async Task<IReadOnlyDictionary<(Guid InvoiceId, Guid ProjectId), Money>> BilledAsync(
        IReadOnlyList<RaisedInvoice> issued, CancellationToken cancellationToken)
    {
        var currencyOf = issued.ToDictionary(invoice => invoice.Id, invoice => invoice.Currency);
        Guid[] invoiceIds = [.. currencyOf.Keys];
        var sums = await db.Set<LineRow>().AsNoTracking()
            .Where(line => invoiceIds.Contains(line.InvoiceId))
            .GroupBy(line => new { line.InvoiceId, line.ProjectId })
            .Select(group => new { group.Key.InvoiceId, group.Key.ProjectId, Amount = group.Sum(line => line.Amount) })
            .ToListAsync(cancellationToken);
        return sums.ToDictionary(
            sum => (sum.InvoiceId, sum.ProjectId), sum => new Money(sum.Amount, currencyOf[sum.InvoiceId]));
    }
}
