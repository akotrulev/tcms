using System.Text.RegularExpressions;
using Tcms.Billing;
using Tcms.Crm;
using Tcms.Http.Contract;
using Tcms.Tracker;
using Role = Tcms.Identity.Persistence.Role;

namespace Tcms.Server.Seeding;

/// <summary>
/// Clients, rate cards, approved hours, budgets, expenses, an issued invoice and a draft. It runs once per filled project, so
/// everything is found or created.
/// </summary>
/// <remarks>
/// Three clients by slot: a EUR card with a floor and the issued invoice; a CHF card without one and the draft; and one with no
/// card at all. A fourth project gets no client, which is a state.
/// </remarks>
public sealed partial class DemoBillingSeeder(
    IClientService clients,
    IProjectClientService projectClients,
    IIssueFactProjection issueFacts,
    DemoTimeSeeder timeSeeder,
    IRateCardService rateCards,
    IBudgetService budgets,
    IExpenseService expenses,
    IInvoiceService invoices,
    TimeProvider time)
{
    private static readonly ClientSlot[] Slots =
    [
        new("Acme Retail", "Stockholm", "Retail", "EUR"),
        new("Bergstrom Health", "Zurich", "Healthcare", "CHF"),
        new("Kessler Clinic", "Vienna", "Healthcare", null),
    ];

    /// <summary>
    /// All three clients or nothing: the slot decides the currency, so a missing client would give another one the wrong card. The
    /// issue facts are refreshed first, because time names a subject from the projection and the issues are a moment old.
    /// </summary>
    public async Task SeedAsync(
        DemoCast cast,
        Guid projectId,
        IReadOnlyList<string> issueKeys,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(issueKeys);
        var admin = cast.AdminId;
        var roster = await ClientsAsync(admin, cancellationToken);
        if (roster.Count != Slots.Length)
        {
            report.Note($"expected {Slots.Length} demo clients and found {roster.Count}, so nothing billing-related was seeded");
            return;
        }

        var slot = await SlotAsync(admin, roster, projectId, cancellationToken);
        if (slot < 0)
        {
            report.Line(label, "billing — no client, which is a state and not a gap (019 D-p)");
            return;
        }

        var client = roster[slot];

        await issueFacts.RefreshAsync(cancellationToken);

        await RateCardAsync(cast, client, slot, report, cancellationToken);
        await timeSeeder.HoursAsync(cast, issueKeys.Count == 0 ? null : issueKeys[0], slot, report, cancellationToken);
        await BudgetAsync(admin, projectId, slot, report, cancellationToken);
        await ExpenseAsync(admin, projectId, slot, report, cancellationToken);
        await InvoiceAsync(admin, client, slot, report, cancellationToken);

        var card = Slots[slot].Currency is { } currency ? $"{currency} card" : "no rate card, deliberately";
        report.Line(label, $"billing — {client.Name} · {card}");
    }

    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private DateOnly ThisMonth => new(Today.Year, Today.Month, 1);

    /// <summary>
    /// The three clients in slot order, only the missing names created: a second create of a name is not a lookup.
    /// </summary>
    private async Task<IReadOnlyList<Client>> ClientsAsync(Guid admin, CancellationToken cancellationToken)
    {
        var existing = await ListedAsync(admin, cancellationToken);
        foreach (var wanted in Slots.Where(slot => existing.All(client => client.Name != slot.Name)))
        {
            await clients.CreateAsync(
                admin, new ClientBody(wanted.Name, wanted.Location, wanted.Industry, null, null, null), cancellationToken);
        }

        var listed = await ListedAsync(admin, cancellationToken);
        List<Client> ordered = [];
        foreach (var wanted in Slots)
        {
            if (listed.FirstOrDefault(client => client.Name == wanted.Name) is { } found)
            {
                ordered.Add(found);
                await ContactAsync(admin, found, cancellationToken);
            }
        }

        return ordered;
    }

    private async Task<IReadOnlyList<Client>> ListedAsync(Guid admin, CancellationToken cancellationToken) =>
        await clients.ListAsync(admin, null, null, cancellationToken) is CrmOutcome<IReadOnlyList<Client>>.Written listed
            ? listed.Value
            : [];

    /// <summary>One contact per client, so an invoice has somebody to address.</summary>
    private async Task ContactAsync(Guid admin, Client client, CancellationToken cancellationToken)
    {
        if (client.ContactCount > 0)
        {
            return;
        }

        var domain = NotSlugCharacter().Replace(client.Name.ToLowerInvariant(), "");
        await clients.AddContactAsync(
            admin,
            client.Id,
            new ClientContactBody("Accounts payable", "Finance", $"invoices@{domain}.test", null),
            cancellationToken);
    }

    /// <summary>
    /// The client the project is already attached to, else the first with no project, which it is then attached to. Moving a
    /// project would reprice the drafts on both sides.
    /// </summary>
    /// <returns>The slot, or -1 when every client already has a project.</returns>
    private async Task<int> SlotAsync(
        Guid admin, IReadOnlyList<Client> roster, Guid projectId, CancellationToken cancellationToken)
    {
        for (var slot = 0; slot < roster.Count; slot++)
        {
            if (await clients.ReadAsync(admin, roster[slot].Id, cancellationToken) is CrmOutcome<ClientDetail>.Written detail
                && detail.Value.Projects.Any(project => project.Id == projectId))
            {
                return slot;
            }
        }

        for (var slot = 0; slot < roster.Count; slot++)
        {
            if (roster[slot].ProjectCount == 0)
            {
                await projectClients.AttachAsync(admin, projectId, roster[slot].Id, cancellationToken);
                return slot;
            }
        }

        return -1;
    }

    /// <summary>
    /// Three rungs at three effective dates for the first client; a named role and no floor for the second, so other people's
    /// approved hours are counted and unpriced; none for the third.
    /// </summary>
    private async Task RateCardAsync(
        DemoCast cast, Client client, int slot, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var admin = cast.AdminId;
        if (Slots[slot].Currency is not { } currency || await HasCardAsync(admin, client.Id, cancellationToken))
        {
            return;
        }

        var lastMonth = ThisMonth.AddMonths(-1);
        RateCardEntryBody[] rungs = slot == 0
            ?
            [
                new("ALL_ROLES", null, null, 95, lastMonth.AddMonths(-6)),
                new("ROLE", null, Role.TestLeadId, 120, lastMonth),
                new("PERSON", cast.Engineer, null, 140, ThisMonth),
            ]
            : [new("ROLE", null, Role.TestLeadId, 150, ThisMonth.AddMonths(-3))];

        if (await rateCards.CreateAsync(admin, new RateCardBody(client.Id, currency, rungs), cancellationToken)
            is not BillingOutcome<RateCard>.Written)
        {
            report.Note($"the rate card for {client.Name} was refused");
        }
    }

    private async Task<bool> HasCardAsync(Guid admin, Guid clientId, CancellationToken cancellationToken) =>
        await rateCards.ListAsync(admin, cancellationToken) is BillingOutcome<IReadOnlyList<RateCardSlot>>.Written listed
        && listed.Value.Any(row => row.Client.Id == clientId && row.Card is not null);

    /// <summary>A money ceiling, an hours ceiling, and a project with neither.</summary>
    private async Task BudgetAsync(
        Guid admin, Guid projectId, int slot, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var wanted = slot switch
        {
            0 => new BudgetBody("MONEY", 40000, "EUR"),
            1 => new BudgetBody("HOURS", 200, null),
            _ => null,
        };
        if (wanted is not null
            && await budgets.SetAsync(admin, projectId, wanted, cancellationToken) is not BillingOutcome<Budget>.Written)
        {
            report.Note($"the demo budget was refused on project {projectId}");
        }
    }

    /// <summary>One recorded cost per billed project, never an invoice line.</summary>
    private async Task ExpenseAsync(
        Guid admin, Guid projectId, int slot, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (slot > 1
            || await expenses.ListAsync(admin, projectId, null, null, cancellationToken)
                is BillingOutcome<IReadOnlyList<Expense>>.Written { Value.Count: > 0 })
        {
            return;
        }

        var wanted = slot == 0
            ? new ExpenseBody(projectId, Today.AddDays(-20), "Device lab hire for the release regression", 640, "EUR")
            : new ExpenseBody(projectId, Today.AddDays(-6), "Accessibility audit, external", 1800, "CHF");
        if (await expenses.RecordAsync(admin, wanted, cancellationToken) is not BillingOutcome<Expense>.Written)
        {
            report.Note($"the demo expense was refused on project {projectId}");
        }
    }

    /// <summary>
    /// Last month's issued on the client with a floor, this month's left a draft on the one without. Guarded by reading: a second
    /// run would raise an empty invoice for hours the first one took.
    /// </summary>
    private async Task InvoiceAsync(
        Guid admin, Client client, int slot, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (slot > 1
            || await invoices.ListAsync(admin, client.Id, null, cancellationToken)
                is BillingOutcome<IReadOnlyList<Invoice>>.Written { Value.Count: > 0 })
        {
            return;
        }

        var month = ThisMonth.AddMonths(slot == 0 ? -1 : 0);
        var draft = new InvoiceDraftBody(client.Id, month, month.AddMonths(1).AddDays(-1), null);
        if (await invoices.DraftAsync(admin, draft, cancellationToken) is not BillingOutcome<InvoiceDetail>.Written written)
        {
            report.Note($"the demo invoice for {client.Name} was refused");
            return;
        }

        if (slot == 0
            && await invoices.IssueAsync(admin, written.Value.Invoice.Id, cancellationToken)
                is not BillingOutcome<InvoiceDetail>.Written { Value.Invoice.Status: InvoiceStatus.ISSUED })
        {
            report.Note($"the demo invoice for {client.Name} could not be issued");
        }
    }

    [GeneratedRegex("[^a-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NotSlugCharacter();

    private sealed record ClientSlot(string Name, string Location, string Industry, string? Currency);
}
