using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using InvoiceRow = Tcms.Billing.Persistence.Invoice;
using InvoiceView = Tcms.Http.Contract.Invoice;
using LineEntryRow = Tcms.Billing.Persistence.InvoiceLineEntry;
using LineRow = Tcms.Billing.Persistence.InvoiceLine;

namespace Tcms.Billing;

/// <summary>
/// The invoice lifecycle — the write half of the Java <c>InvoiceService</c>. A draft writes one row and not one line; issuing
/// writes the lines, the hours behind them, the number and the total in one transaction, and no operation updates a line after it
/// (019 D-c). Three company-wide keys: reading, drafting and discarding, and issuing, which moves a state that cannot be moved back.
/// </summary>
internal sealed class InvoiceService(
    TcmsDbContext db,
    IProjectAccess access,
    IClientDirectory clients,
    RateCardService rateCards,
    InvoiceReader reader,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IInvoiceService
{
    private const string Read = "billing:read";
    private const string Draft = "billing:invoice";
    private const string Issue = "billing:issue";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Drafts and issued together, newest period first.</summary>
    public async Task<BillingOutcome<IReadOnlyList<InvoiceView>>> ListAsync(
        Guid userId, Guid? clientId, InvoiceStatus? status, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<IReadOnlyList<InvoiceView>>.Forbidden();
        }

        var query = db.Set<InvoiceRow>().AsNoTracking();
        if (clientId is { } only)
        {
            query = query.Where(invoice => invoice.ClientId == only);
        }

        if (status is { } wanted)
        {
            var stored = wanted.ToString();
            query = query.Where(invoice => invoice.Status == stored);
        }

        var invoices = await query
            .OrderByDescending(invoice => invoice.PeriodStart)
            .ThenByDescending(invoice => invoice.CreatedAt)
            .ThenByDescending(invoice => invoice.Id)
            .ToListAsync(cancellationToken);
        return new BillingOutcome<IReadOnlyList<InvoiceView>>.Written(await reader.ListAsync(invoices, cancellationToken));
    }

    public async Task<BillingOutcome<InvoiceDetail>> ReadAsync(Guid userId, Guid invoiceId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Read, cancellationToken))
        {
            return new BillingOutcome<InvoiceDetail>.Forbidden();
        }

        return await db.Set<InvoiceRow>().AsNoTracking()
            .SingleOrDefaultAsync(invoice => invoice.Id == invoiceId, cancellationToken) is { } row
            ? new BillingOutcome<InvoiceDetail>.Written(await reader.DetailAsync(row, cancellationToken))
            : new BillingOutcome<InvoiceDetail>.Missing();
    }

    /// <summary>
    /// A header and no line. The client is looked up under the company filter, because the foreign key ignores RLS and another
    /// company's client would satisfy it. A client with no rate card is refused, since nothing on the draft could be priced; the
    /// currency is the card's, and the contact chosen now is the one the invoice keeps addressing.
    /// </summary>
    public async Task<BillingOutcome<InvoiceDetail>> DraftAsync(
        Guid userId, InvoiceDraftBody body, CancellationToken cancellationToken)
    {
        using var activity = Start(BillingTelemetry.InvoiceDraftSpan, userId);
        return Traced(activity, await DraftHeaderAsync(userId, body, cancellationToken));
    }

    /// <summary>
    /// Writes the draft's lines as they stand now, numbers it and locks it. Two issues may race for one number or for the same
    /// hours; the database refuses the second, which is tried once more from the start and so numbers after the first and no longer
    /// offers the hours it took. A second collision is not caught.
    /// </summary>
    public async Task<BillingOutcome<InvoiceDetail>> IssueAsync(Guid userId, Guid invoiceId, CancellationToken cancellationToken)
    {
        using var activity = Start(BillingTelemetry.InvoiceIssueSpan, userId);
        if (!await access.CanDoInCompanyAsync(userId, Issue, cancellationToken))
        {
            return Traced<InvoiceDetail>(activity, new BillingOutcome<InvoiceDetail>.Forbidden());
        }

        try
        {
            return Issued(activity, await IssueOnceAsync(userId, invoiceId, cancellationToken));
        }
        catch (DbUpdateException collided) when (CollidedWithAnotherIssue(collided))
        {
            activity?.SetTag(BillingTelemetry.RetriedTag, true);
            db.ChangeTracker.Clear();
            return Issued(activity, await IssueOnceAsync(userId, invoiceId, cancellationToken));
        }
    }

    /// <summary>
    /// A draft reserved nothing, so discarding one frees nothing. An issued invoice was sent and nothing unsends it: 409. The delete
    /// carries the version read, so an issue that commits in between keeps its invoice.
    /// </summary>
    public async Task<BillingOutcome<Guid>> DiscardAsync(Guid userId, Guid invoiceId, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Draft, cancellationToken))
        {
            return new BillingOutcome<Guid>.Forbidden();
        }

        if (await db.Set<InvoiceRow>().SingleOrDefaultAsync(invoice => invoice.Id == invoiceId, cancellationToken) is not { } row)
        {
            return new BillingOutcome<Guid>.Missing();
        }

        if (!row.IsDraft)
        {
            var client = (await clients.NamesOfAsync([row.ClientId], cancellationToken))[row.ClientId];
            return new BillingOutcome<Guid>.Conflict(
                "That invoice has been issued",
                $"Its lines are a record of what was sent to {client}. Nothing on this surface unsends an invoice, "
                + "so an issued one cannot be discarded.");
        }

        db.Remove(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new BillingOutcome<Guid>.Stale("invoice");
        }

        return new BillingOutcome<Guid>.Removed();
    }

    private static bool CollidedWithAnotherIssue(DbUpdateException failed) =>
        failed.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "uq_invoice_seq" or "uq_invoice_number" or "uq_invoice_line_entry_time",
        };

    private static BillingOutcome<InvoiceDetail> Issued(Activity? activity, BillingOutcome<InvoiceDetail> outcome)
    {
        if (outcome is BillingOutcome<InvoiceDetail>.Written)
        {
            BillingTelemetry.InvoicesIssued.Add(1);
        }

        return Traced(activity, outcome);
    }

    private static BillingOutcome<T> Traced<T>(Activity? activity, BillingOutcome<T> outcome)
    {
        activity?.SetTag(TelemetryAttributes.Outcome, outcome switch
        {
            BillingOutcome<T>.Written => "written",
            BillingOutcome<T>.Forbidden => "forbidden",
            BillingOutcome<T>.Missing => "missing",
            BillingOutcome<T>.Invalid => "invalid",
            BillingOutcome<T>.Conflict => "conflict",
            BillingOutcome<T>.Stale => "stale",
            _ => throw new InvalidOperationException($"Unmapped billing outcome {outcome.GetType().Name}."),
        });
        return outcome;
    }

    private Activity? Start(string span, Guid userId)
    {
        var activity = BillingTelemetry.Source.StartActivity(span);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        return activity;
    }

    private async Task<BillingOutcome<InvoiceDetail>> DraftHeaderAsync(
        Guid userId, InvoiceDraftBody body, CancellationToken cancellationToken)
    {
        if (!await access.CanDoInCompanyAsync(userId, Draft, cancellationToken))
        {
            return new BillingOutcome<InvoiceDetail>.Forbidden();
        }

        if (body.ClientId is not { } clientId || !await clients.ExistsInCompanyAsync(clientId, cancellationToken))
        {
            return new BillingOutcome<InvoiceDetail>.Invalid("clientId", "That client does not exist.");
        }

        var (edit, refusal) = InvoiceDraftEdit.Validate(body);
        if (edit is null)
        {
            return new BillingOutcome<InvoiceDetail>.Invalid(refusal!.Field, refusal.Message);
        }

        if (!(await rateCards.CardsForAsync([clientId], cancellationToken)).TryGetValue(clientId, out var card))
        {
            return new BillingOutcome<InvoiceDetail>.Invalid(
                "clientId",
                "That client has no rate card, so nothing could be priced. Set one on the Billing screen first.");
        }

        var contacts = await clients.ContactsOfAsync(clientId, cancellationToken);
        var drafted = InvoiceRow.Draft(
            ids.NewId(),
            CompanyId,
            clientId,
            edit.PeriodStart,
            edit.PeriodEnd,
            card.Currency,
            edit.TermsDays,
            contacts.Count > 0 ? contacts[0].Id : null,
            time.GetUtcNow());
        db.Add(drafted);
        await db.SaveChangesAsync(cancellationToken);
        return new BillingOutcome<InvoiceDetail>.Written(await reader.DetailAsync(drafted, cancellationToken));
    }

    private async Task<BillingOutcome<InvoiceDetail>> IssueOnceAsync(
        Guid userId, Guid invoiceId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await db.Set<InvoiceRow>().SingleOrDefaultAsync(row => row.Id == invoiceId, cancellationToken) is not { } invoice)
        {
            return new BillingOutcome<InvoiceDetail>.Missing();
        }

        if (!invoice.IsDraft)
        {
            return new BillingOutcome<InvoiceDetail>.Conflict(
                "That invoice is already issued",
                $"It is {invoice.Number}, issued once and numbered once. Re-issuing would either reprice a sent document or "
                + "silently do nothing, and both are worse than a refusal that names the state.");
        }

        var now = time.GetUtcNow();
        var lines = await reader.DraftLinesAsync(invoice, cancellationToken);
        Write(invoice, lines, now);
        var seq = (await db.Set<InvoiceRow>().MaxAsync(row => row.Seq, cancellationToken) ?? 0) + 1;
        invoice.Issue(seq, InvoiceNumbers.Render(now, seq), lines.Aggregate(0.00m, (sum, line) => sum + line.Amount), userId, now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new BillingOutcome<InvoiceDetail>.Stale("invoice");
        }

        var detail = await reader.DetailAsync(invoice, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new BillingOutcome<InvoiceDetail>.Written(detail);
    }

    /// <summary>The one place a line and the hours behind it come into existence.</summary>
    private void Write(InvoiceRow invoice, IReadOnlyList<ComposedLine> lines, DateTimeOffset now)
    {
        foreach (var line in lines)
        {
            var lineId = ids.NewId();
            db.Add(LineRow.Record(
                lineId,
                invoice.CompanyId,
                invoice.Id,
                line.ProjectId,
                line.Scope.ToString(),
                line.PersonId,
                line.RoleId,
                line.AppliesTo,
                line.Hours,
                line.Rate,
                line.Amount,
                now));
            db.AddRange(line.Entries.Select(entry => LineEntryRow.Snapshot(
                ids.NewId(),
                invoice.CompanyId,
                lineId,
                entry.TimeEntryId,
                entry.SpentOn,
                entry.Hours,
                entry.PersonName,
                entry.SubjectKey,
                entry.SubjectTitle,
                entry.ApprovedAt,
                entry.ApprovedBy,
                now)));
        }
    }
}
