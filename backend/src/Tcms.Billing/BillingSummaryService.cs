using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using InvoiceRow = Tcms.Billing.Persistence.Invoice;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>
/// The four figures at the top of the Billing screen — the Java <c>BillingSummaryService</c>. What is draftable is priced as a draft
/// prices it, so the figure and the document cannot disagree; the year's invoiced total is of what was issued.
/// </summary>
internal sealed class BillingSummaryService(
    TcmsDbContext db,
    IProjectAccess access,
    ApprovedTimeFacts hours,
    RateCardService rateCards,
    PersonRoles personRoles,
    TimeProvider time)
{
    private const string Read = "billing:read";

    /// <param name="on">A day of the month asked about; today when absent.</param>
    public async Task<BillingOutcome<BillingSummary>> ReadAsync(
        Guid userId, DateOnly? on, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<BillingSummary>.Forbidden();
        }

        var day = on ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var (from, to) = BillingWindows.YearOf(day);
        var issuedThisYear = await db.Set<InvoiceRow>().AsNoTracking()
            .Where(invoice => invoice.Status == nameof(InvoiceStatus.ISSUED) && invoice.IssuedAt >= from && invoice.IssuedAt < to)
            .Select(invoice => new { invoice.ClientId, invoice.Currency, invoice.TotalAmount })
            .ToListAsync(cancellationToken);
        var invoiced = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var invoice in issuedThisYear)
        {
            invoiced[invoice.Currency] = invoiced.GetValueOrDefault(invoice.Currency) + (invoice.TotalAmount ?? 0m);
        }

        var (draftable, unapproved) = await DraftableAsync(day, cancellationToken);
        return new BillingOutcome<BillingSummary>.Written(new BillingSummary(
            issuedThisYear.Select(invoice => invoice.ClientId).Distinct().Count(),
            [.. draftable.Select(BillingViews.Money)],
            [.. DraftableTotals.ByCurrency(invoiced).Select(BillingViews.Money)],
            decimal.ToDouble(unapproved)));
    }

    /// <summary>
    /// Unapproved hours are counted on every project, billable or not, since none is on any draft; only a project with a client has
    /// hours that could be priced.
    /// </summary>
    private async Task<(IReadOnlyList<Money> Draftable, decimal Unapproved)> DraftableAsync(
        DateOnly day, CancellationToken cancellationToken)
    {
        var (first, last) = BillingWindows.MonthOf(day);
        var projects = await db.Set<ProjectEntity>().AsNoTracking()
            .Select(project => new { project.Id, project.ClientId })
            .ToListAsync(cancellationToken);
        var unapproved = (await hours.UnapprovedOnAsync([.. projects.Select(project => project.Id)], first, last, cancellationToken))
            .Sum(row => row.Hours);
        var clientOf = projects
            .Where(project => project.ClientId is not null)
            .ToDictionary(project => project.Id, project => project.ClientId.GetValueOrDefault());
        var entries = await hours.DraftableOnAsync([.. clientOf.Keys], first, last, cancellationToken);
        if (entries.Count == 0)
        {
            return ([], unapproved);
        }

        var cards = await rateCards.CardsForAsync([.. clientOf.Values.Distinct()], cancellationToken);
        var cardByProject = clientOf
            .Where(project => cards.ContainsKey(project.Value))
            .ToDictionary(project => project.Key, project => cards[project.Value]);
        var held = await personRoles.HeldByAsync([.. entries.Select(entry => entry.PersonId).Distinct()], cancellationToken);
        return (DraftableTotals.Of(entries, cardByProject, held), unapproved);
    }
}
