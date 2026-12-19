using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using CardRow = Tcms.Billing.Persistence.RateCard;
using CardView = Tcms.Http.Contract.RateCard;
using EntryRow = Tcms.Billing.Persistence.RateCardEntry;
using EntryView = Tcms.Http.Contract.RateCardEntry;

namespace Tcms.Billing;

/// <summary>
/// Rate cards, one per client — the Java <c>RateCardService</c>. Both keys are company-wide, and every operation asks its key before
/// it looks for its target. A delete is never refused for an issued invoice: its lines carry the rate as a number (019 D-c).
/// </summary>
internal sealed class RateCardService(
    TcmsDbContext db,
    IProjectAccess access,
    IClientDirectory clients,
    EntryLabels labels,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IRateCardService
{
    private const string Read = "ratecard:read";
    private const string Manage = "ratecard:manage";
    private const string OnePerClient = "uq_rate_card_client";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One slot per active client, with its card or none: a client without one is the row that offers to set it.</summary>
    public async Task<BillingOutcome<IReadOnlyList<RateCardSlot>>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<IReadOnlyList<RateCardSlot>>.Forbidden();
        }

        var active = await clients.ActiveClientsAsync(cancellationToken);
        Guid[] clientIds = [.. active.Select(client => client.Id)];
        var cards = await db.Set<CardRow>().AsNoTracking()
            .Where(card => clientIds.Contains(card.ClientId))
            .ToListAsync(cancellationToken);
        var rungs = await EntriesOfAsync([.. cards.Select(card => card.Id)], cancellationToken);
        var resolved = await labels.ForAsync([.. rungs.SelectMany(group => group)], cancellationToken);
        var byClient = cards.ToDictionary(card => card.ClientId);
        return new BillingOutcome<IReadOnlyList<RateCardSlot>>.Written(
        [
            .. active.Select(client => new RateCardSlot(
                byClient.TryGetValue(client.Id, out var card) ? View(card, client, rungs[card.Id], resolved) : null,
                client)),
        ]);
    }

    public async Task<BillingOutcome<CardView>> ReadAsync(Guid userId, Guid rateCardId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<CardView>.Forbidden();
        }

        return await db.Set<CardRow>().AsNoTracking().SingleOrDefaultAsync(card => card.Id == rateCardId, cancellationToken)
            is { } row
            ? new BillingOutcome<CardView>.Written(await ViewOfAsync(row, cancellationToken))
            : new BillingOutcome<CardView>.Missing();
    }

    public async Task<BillingOutcome<CardView>> CreateAsync(Guid userId, RateCardBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Manage, cancellationToken))
        {
            return new BillingOutcome<CardView>.Forbidden();
        }

        // The foreign key ignores RLS, so another company's client would satisfy it: this is the check the constraint is not.
        if (body.ClientId is not { } clientId || !await clients.ExistsInCompanyAsync(clientId, cancellationToken))
        {
            return new BillingOutcome<CardView>.Invalid("clientId", "That client does not exist.");
        }

        var (edit, refusal) = RateCardEdit.Validate(body);
        if (edit is null)
        {
            return new BillingOutcome<CardView>.Invalid(refusal!.Field, refusal.Message);
        }

        if (await db.Set<CardRow>().AnyAsync(card => card.ClientId == clientId, cancellationToken))
        {
            return AlreadyHasACard();
        }

        var now = time.GetUtcNow();
        var card = CardRow.Create(ids.NewId(), CompanyId, clientId, edit.Currency, now);
        db.Add(card);
        db.AddRange(Rows(card, edit, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException violated)
            when (violated.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: OnePerClient })
        {
            return AlreadyHasACard();
        }

        return new BillingOutcome<CardView>.Written(await ViewOfAsync(card, cancellationToken));
    }

    /// <summary>A full replacement, entries included. The body's client is ignored: a card does not move between clients.</summary>
    public async Task<BillingOutcome<CardView>> UpdateAsync(
        Guid userId, Guid rateCardId, RateCardBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Manage, cancellationToken))
        {
            return new BillingOutcome<CardView>.Forbidden();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.Set<CardRow>().SingleOrDefaultAsync(card => card.Id == rateCardId, cancellationToken) is not { } row)
        {
            return new BillingOutcome<CardView>.Missing();
        }

        var (edit, refusal) = RateCardEdit.Validate(body);
        if (edit is null)
        {
            return new BillingOutcome<CardView>.Invalid(refusal!.Field, refusal.Message);
        }

        var now = time.GetUtcNow();
        await db.Set<EntryRow>().Where(entry => entry.RateCardId == row.Id).ExecuteDeleteAsync(cancellationToken);
        row.Apply(edit.Currency, now);
        db.AddRange(Rows(row, edit, now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new BillingOutcome<CardView>.Stale("rate card");
        }

        await transaction.CommitAsync(cancellationToken);
        return new BillingOutcome<CardView>.Written(await ViewOfAsync(row, cancellationToken));
    }

    /// <summary>The entries go with the card, by the database's cascade.</summary>
    public async Task<BillingOutcome<Guid>> DeleteAsync(Guid userId, Guid rateCardId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Manage, cancellationToken))
        {
            return new BillingOutcome<Guid>.Forbidden();
        }

        return await db.Set<CardRow>().Where(card => card.Id == rateCardId).ExecuteDeleteAsync(cancellationToken) == 0
            ? new BillingOutcome<Guid>.Missing()
            : new BillingOutcome<Guid>.Removed();
    }

    /// <summary>
    /// The card of each of <paramref name="clientIds"/> that has one, by client, in two queries. It gates nothing: the caller has
    /// already decided who may learn what follows from it.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, PricedCard>> CardsForAsync(
        IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken)
    {
        if (clientIds.Count == 0)
        {
            return new Dictionary<Guid, PricedCard>();
        }

        var cards = await db.Set<CardRow>().AsNoTracking()
            .Where(card => clientIds.Contains(card.ClientId))
            .ToListAsync(cancellationToken);
        var rungs = await EntriesOfAsync([.. cards.Select(card => card.Id)], cancellationToken);
        return cards.ToDictionary(card => card.ClientId, card => new PricedCard(card.Currency, [.. rungs[card.Id]]));
    }

    private static BillingOutcome<CardView>.Conflict AlreadyHasACard() => new(
        "That client already has a rate card",
        "A client has one rate card, and its entries are how a rate changes over time. Edit the existing card instead.");

    /// <summary>The entries of these cards, the latest effective first and then in the order they were written.</summary>
    private async Task<ILookup<Guid, EntryRow>> EntriesOfAsync(Guid[] cardIds, CancellationToken cancellationToken) =>
        (await db.Set<EntryRow>().AsNoTracking()
            .Where(entry => cardIds.Contains(entry.RateCardId))
            .OrderByDescending(entry => entry.EffectiveFrom).ThenBy(entry => entry.Id)
            .ToListAsync(cancellationToken))
        .ToLookup(entry => entry.RateCardId);

    private IEnumerable<EntryRow> Rows(CardRow card, RateCardEdit edit, DateTimeOffset now) =>
        edit.Entries.Select(rung => EntryRow.Create(
            ids.NewId(),
            card.CompanyId,
            card.Id,
            rung.Scope.ToString(),
            rung.PersonId,
            rung.RoleId,
            rung.HourlyRate,
            rung.EffectiveFrom,
            now));

    private async Task<CardView> ViewOfAsync(CardRow card, CancellationToken cancellationToken)
    {
        var names = await clients.NamesOfAsync([card.ClientId], cancellationToken);
        var rungs = (await EntriesOfAsync([card.Id], cancellationToken))[card.Id].ToList();
        var resolved = await labels.ForAsync(rungs, cancellationToken);
        return View(card, new ClientRef(card.ClientId, names[card.ClientId]), rungs, resolved);
    }

    private static CardView View(CardRow card, ClientRef client, IEnumerable<EntryRow> rungs, Labels resolved) => new(
        client,
        card.Currency,
        [
            .. rungs.Select(rung =>
            {
                var scope = Enum.Parse<RateCardScope>(rung.Scope);
                return new EntryView(
                    resolved.Of(scope, rung.PersonId, rung.RoleId),
                    BillingViews.Day(rung.EffectiveFrom),
                    decimal.ToDouble(rung.HourlyRate),
                    rung.Id,
                    rung.PersonId,
                    rung.RoleId,
                    scope);
            }),
        ],
        card.Id);
}
