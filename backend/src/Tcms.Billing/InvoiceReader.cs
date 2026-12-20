using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using InvoiceRow = Tcms.Billing.Persistence.Invoice;
using InvoiceView = Tcms.Http.Contract.Invoice;
using LineEntryRow = Tcms.Billing.Persistence.InvoiceLineEntry;
using LineRow = Tcms.Billing.Persistence.InvoiceLine;
using LineView = Tcms.Http.Contract.InvoiceLine;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Billing;

/// <summary>
/// An invoice as it reads — the read half of the Java <c>InvoiceService</c>. A draft's lines are computed here on every read, from
/// the approved hours that exist now, and stored nowhere; an issued invoice's are the rows its issue wrote (019 D-c). It gates
/// nothing: <see cref="InvoiceService"/> has already decided who may see money.
/// </summary>
internal sealed class InvoiceReader(
    TcmsDbContext db,
    ApprovedTimeFacts hours,
    IssueSubjectFacts subjects,
    RateCardService rateCards,
    PersonRoles personRoles,
    EntryLabels labels,
    BudgetService budgets,
    IClientDirectory clients,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    /// <summary>What a person who cannot be resolved is called — never an invented name.</summary>
    private const string Unresolved = "Unknown";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>
    /// The list's rows, in the order given. Every draft is priced, because it stores no total; the issued invoices, which are the
    /// ones that accumulate, cost one read of their stored lines together.
    /// </summary>
    public async Task<IReadOnlyList<InvoiceView>> ListAsync(
        IReadOnlyList<InvoiceRow> invoices, CancellationToken cancellationToken)
    {
        var figures = await DraftFiguresAsync([.. invoices.Where(invoice => invoice.IsDraft)], cancellationToken);
        Guid[] issuedIds = [.. invoices.Where(invoice => !invoice.IsDraft).Select(invoice => invoice.Id)];
        var stored = await db.Set<LineRow>().AsNoTracking()
            .Where(line => issuedIds.Contains(line.InvoiceId))
            .GroupBy(line => line.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Lines = group.Count(), Hours = group.Sum(line => line.Hours) })
            .ToDictionaryAsync(row => row.InvoiceId, cancellationToken);
        var clientNames = await clients.NamesOfAsync(
            [.. invoices.Select(invoice => invoice.ClientId).Distinct()], cancellationToken);
        var issuers = await NamesOfAsync(invoices.Select(invoice => invoice.IssuedBy).OfType<Guid>(), cancellationToken);
        return
        [
            .. invoices.Select(invoice =>
            {
                var (total, count, billed) = invoice.IsDraft
                    ? figures[invoice.Id]
                    : stored.TryGetValue(invoice.Id, out var lines)
                        ? (StoredTotal(invoice), lines.Lines, lines.Hours)
                        : (StoredTotal(invoice), 0, 0m);
                return View(invoice, clientNames[invoice.ClientId], total, count, billed, issuers);
            }),
        ];
    }

    /// <summary>
    /// The one invoice with its lines, their hours, what is left out and what it does to the budgets. An issued invoice reports
    /// only the hours still unapproved: its own are on its lines, and others of the period belong to the next draft.
    /// </summary>
    public async Task<InvoiceDetail> DetailAsync(InvoiceRow invoice, CancellationToken cancellationToken)
    {
        var projectNames = await ProjectNamesOfAsync([invoice.ClientId], cancellationToken);
        Guid[] projectIds = [.. projectNames[invoice.ClientId].Keys];
        (DraftPricing Draft, PricedCard? Card)? pricing = invoice.IsDraft
            ? await PriceAsync(invoice, projectNames[invoice.ClientId], cancellationToken)
            : null;
        var lines = pricing is { } priced
            ? await LabelledAsync(priced.Draft, priced.Card, cancellationToken)
            : await StoredLinesAsync(invoice.Id, cancellationToken);

        var unapproved = await hours.UnapprovedOnAsync(projectIds, invoice.PeriodStart, invoice.PeriodEnd, cancellationToken);
        PersonHours[] unpriced =
            [.. pricing?.Draft.Unpriced.Select(entry => new PersonHours(entry.PersonId, entry.Hours)) ?? []];
        var personNames = await NamesOfAsync(
            unapproved.Concat(unpriced).Select(row => row.PersonId), cancellationToken);
        ExcludedHours?[] excluded =
        [
            ExclusionBuckets.Of(ExcludedHoursReason.NOT_APPROVED, unapproved, personNames),
            ExclusionBuckets.Of(ExcludedHoursReason.NO_RATE, unpriced, personNames),
        ];

        var issuers = await NamesOfAsync(new[] { invoice.IssuedBy }.OfType<Guid>(), cancellationToken);
        var clientName = (await clients.NamesOfAsync([invoice.ClientId], cancellationToken))[invoice.ClientId];
        var view = View(
            invoice,
            clientName,
            pricing?.Draft.Total ?? StoredTotal(invoice),
            lines.Count,
            lines.Sum(line => line.Hours),
            issuers);
        var names = await LineProjectNamesAsync(lines, cancellationToken);
        return new InvoiceDetail(
            await BillToAsync(invoice, cancellationToken),
            await budgets.ViewsForAsync([.. names.Keys], cancellationToken),
            [
                .. lines.SelectMany(line => line.Entries)
                    .OrderBy(entry => entry.SpentOn)
                    .ThenBy(entry => entry.PersonName, StringComparer.Ordinal)
                    .Select(Entry),
            ],
            [.. excluded.OfType<ExcludedHours>()],
            view,
            [
                .. lines.Select(line => new LineView(
                    BillingViews.Money(new Money(line.Amount, invoice.Currency)),
                    line.AppliesTo,
                    decimal.ToDouble(line.Hours),
                    line.ProjectId,
                    names[line.ProjectId],
                    decimal.ToDouble(line.Rate),
                    line.Scope)),
            ],
            invoice.TermsDays);
    }

    /// <summary>A draft's lines as they stand now, labelled: what a read shows, and what an issue writes.</summary>
    public async Task<IReadOnlyList<ComposedLine>> DraftLinesAsync(InvoiceRow draft, CancellationToken cancellationToken)
    {
        var projectNames = await ProjectNamesOfAsync([draft.ClientId], cancellationToken);
        var pricing = await PriceAsync(draft, projectNames[draft.ClientId], cancellationToken);
        return await LabelledAsync(pricing.Draft, pricing.Card, cancellationToken);
    }

    private static decimal StoredTotal(InvoiceRow invoice) => invoice.TotalAmount ?? 0.00m;

    private static InvoiceView View(
        InvoiceRow invoice,
        string clientName,
        decimal total,
        int lineCount,
        decimal billedHours,
        IReadOnlyDictionary<Guid, string> issuers) => new(
            decimal.ToDouble(billedHours),
            new ClientRef(invoice.ClientId, clientName),
            invoice.Currency,
            invoice.Id,
            invoice.IssuedAt is { } issuedAt ? BillingViews.Instant(issuedAt) : null,
            invoice.IssuedBy is { } issuedBy ? issuers.GetValueOrDefault(issuedBy, Unresolved) : null,
            lineCount,
            invoice.Number,
            BillingViews.Day(invoice.PeriodEnd),
            BillingViews.Day(invoice.PeriodStart),
            Enum.Parse<InvoiceStatus>(invoice.Status),
            BillingViews.Money(new Money(total, invoice.Currency)));

    /// <summary>
    /// An hour whose issue is not in the projection has no key and no title; the contract's members are not nullable, so they are
    /// served empty.
    /// </summary>
    private static InvoiceEntry Entry(ComposedEntry entry) => new(
        decimal.ToDouble(entry.Hours),
        BillingViews.Instant(entry.ApprovedAt),
        entry.ApprovedBy,
        entry.PersonName,
        BillingViews.Day(entry.SpentOn),
        entry.SubjectKey ?? string.Empty,
        entry.SubjectTitle ?? string.Empty,
        entry.TimeEntryId);

    private async Task<IReadOnlyDictionary<Guid, (decimal Total, int Lines, decimal Hours)>> DraftFiguresAsync(
        IReadOnlyList<InvoiceRow> drafts, CancellationToken cancellationToken)
    {
        if (drafts.Count == 0)
        {
            return new Dictionary<Guid, (decimal, int, decimal)>();
        }

        Guid[] clientIds = [.. drafts.Select(draft => draft.ClientId).Distinct()];
        var projectNames = await ProjectNamesOfAsync(clientIds, cancellationToken);
        var cards = await rateCards.CardsForAsync(clientIds, cancellationToken);
        var draftable = await hours.DraftableOnAsync(
            [.. projectNames.Values.SelectMany(projects => projects.Keys)],
            drafts.Min(draft => draft.PeriodStart),
            drafts.Max(draft => draft.PeriodEnd),
            cancellationToken);
        var held = await personRoles.HeldByAsync(
            [.. draftable.Select(entry => entry.PersonId).Distinct()], cancellationToken);
        return drafts.ToDictionary(
            draft => draft.Id,
            draft =>
            {
                var projects = projectNames[draft.ClientId];
                ApprovedEntry[] own =
                [
                    .. draftable.Where(entry => projects.ContainsKey(entry.ProjectId)
                        && entry.SpentOn >= draft.PeriodStart
                        && entry.SpentOn <= draft.PeriodEnd),
                ];
                var pricing = InvoiceLines.Price(own, cards.GetValueOrDefault(draft.ClientId), held, projects);
                return (pricing.Total, pricing.Lines.Count, pricing.Hours);
            });
    }

    private async Task<(DraftPricing Draft, PricedCard? Card)> PriceAsync(
        InvoiceRow draft, IReadOnlyDictionary<Guid, string> projectNames, CancellationToken cancellationToken)
    {
        var draftable = await hours.DraftableOnAsync(
            [.. projectNames.Keys], draft.PeriodStart, draft.PeriodEnd, cancellationToken);
        var card = (await rateCards.CardsForAsync([draft.ClientId], cancellationToken)).GetValueOrDefault(draft.ClientId);
        var held = await personRoles.HeldByAsync(
            [.. draftable.Select(entry => entry.PersonId).Distinct()], cancellationToken);
        return (InvoiceLines.Price(draftable, card, held, projectNames), card);
    }

    private async Task<IReadOnlyList<ComposedLine>> LabelledAsync(
        DraftPricing pricing, PricedCard? card, CancellationToken cancellationToken)
    {
        var resolved = await labels.ForAsync(card?.Entries ?? [], cancellationToken);
        var entries = pricing.Lines.SelectMany(line => line.Entries).ToList();
        var personNames = await NamesOfAsync(
            entries.Select(entry => entry.PersonId).Concat(entries.Select(entry => entry.ApprovedBy).OfType<Guid>()),
            cancellationToken);
        var issues = await subjects.ByIdsAsync([.. entries.Select(entry => entry.SubjectId).Distinct()], cancellationToken);
        return
        [
            .. pricing.Lines.Select(line => new ComposedLine(
                line.Key.ProjectId,
                line.Key.Scope,
                line.Key.PersonId,
                line.Key.RoleId,
                resolved.Of(line.Key.Scope, line.Key.PersonId, line.Key.RoleId),
                line.Hours,
                line.Key.Rate,
                line.Amount,
                [
                    .. line.Entries.Select(entry =>
                    {
                        var issue = issues.GetValueOrDefault(entry.SubjectId);
                        return new ComposedEntry(
                            entry.TimeEntryId,
                            entry.SpentOn,
                            entry.Hours,
                            personNames.GetValueOrDefault(entry.PersonId, Unresolved),
                            issue?.IssueKey,
                            issue?.Title,
                            entry.ApprovedAt
                                ?? throw new InvalidOperationException("An approved timesheet period carries no decision time."),
                            entry.ApprovedBy is { } approver ? personNames.GetValueOrDefault(approver, Unresolved) : Unresolved);
                    }),
                ])),
        ];
    }

    /// <summary>Read back exactly as written, in the order written: the ids are time-ordered within one instant.</summary>
    private async Task<IReadOnlyList<ComposedLine>> StoredLinesAsync(Guid invoiceId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<LineRow>().AsNoTracking()
            .Where(line => line.InvoiceId == invoiceId)
            .OrderBy(line => line.CreatedAt).ThenBy(line => line.Id)
            .ToListAsync(cancellationToken);
        Guid[] lineIds = [.. rows.Select(row => row.Id)];
        var entries = (await db.Set<LineEntryRow>().AsNoTracking()
                .Where(entry => lineIds.Contains(entry.InvoiceLineId))
                .OrderBy(entry => entry.SpentOn).ThenBy(entry => entry.Id)
                .ToListAsync(cancellationToken))
            .ToLookup(entry => entry.InvoiceLineId);
        return
        [
            .. rows.Select(row => new ComposedLine(
                row.ProjectId,
                Enum.Parse<RateCardScope>(row.Scope),
                row.PersonId,
                row.RoleId,
                row.AppliesTo,
                row.Hours,
                row.RateApplied,
                row.Amount,
                [
                    .. entries[row.Id].Select(entry => new ComposedEntry(
                        entry.TimeEntryId,
                        entry.SpentOn,
                        entry.Hours,
                        entry.PersonName,
                        entry.SubjectKey,
                        entry.SubjectTitle,
                        entry.ApprovedAt,
                        entry.ApprovedBy)),
                ])),
        ];
    }

    /// <summary>The projects each client is billed for now, by id; a client with none has an empty set.</summary>
    private async Task<IReadOnlyDictionary<Guid, IReadOnlyDictionary<Guid, string>>> ProjectNamesOfAsync(
        Guid[] clientIds, CancellationToken cancellationToken)
    {
        var projects = (await db.Set<ProjectEntity>().AsNoTracking()
                .Where(project => project.ClientId != null && clientIds.Contains(project.ClientId.Value))
                .Select(project => new { project.ClientId, project.Id, project.Name })
                .ToListAsync(cancellationToken))
            .ToLookup(project => project.ClientId);
        return clientIds.ToDictionary(
            clientId => clientId,
            clientId => (IReadOnlyDictionary<Guid, string>)projects[clientId].ToDictionary(
                project => project.Id, project => project.Name));
    }

    /// <summary>
    /// By the lines' own project ids, not by the client's projects: a project moved to another client after the issue is still the
    /// project the line bills.
    /// </summary>
    private async Task<IReadOnlyDictionary<Guid, string>> LineProjectNamesAsync(
        IReadOnlyList<ComposedLine> lines, CancellationToken cancellationToken)
    {
        Guid[] projectIds = [.. lines.Select(line => line.ProjectId).Distinct()];
        return await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => projectIds.Contains(project.Id))
            .ToDictionaryAsync(project => project.Id, project => project.Name, cancellationToken);
    }

    /// <summary>The contact stored on the invoice, never whichever is first now; null when it had none or it was deleted.</summary>
    private async Task<ClientContact?> BillToAsync(InvoiceRow invoice, CancellationToken cancellationToken) =>
        invoice.BillToId is { } billTo
            ? (await clients.ContactsOfAsync(invoice.ClientId, cancellationToken)).FirstOrDefault(contact => contact.Id == billTo)
            : null;

    private async Task<IReadOnlyDictionary<Guid, string>> NamesOfAsync(
        IEnumerable<Guid> personIds, CancellationToken cancellationToken)
    {
        Guid[] wanted = [.. personIds.Distinct()];
        return wanted.Length == 0
            ? new Dictionary<Guid, string>()
            : (await people.ResolveAsync(CompanyId, wanted, cancellationToken))
                .ToDictionary(person => person.Key, person => person.Value.DisplayName);
    }
}
