namespace Tcms.Billing;

/// <summary>Drafting and issuing invoices. Public so the host's <c>seed-demo-data</c> writes through it (plan 033 D14).</summary>
public interface IInvoiceService
{
    Task<BillingOutcome<IReadOnlyList<Tcms.Http.Contract.Invoice>>> ListAsync(Guid userId, Guid? clientId, Tcms.Http.Contract.InvoiceStatus? status, CancellationToken cancellationToken);

    Task<BillingOutcome<Tcms.Http.Contract.InvoiceDetail>> DraftAsync(Guid userId, InvoiceDraftBody body, CancellationToken cancellationToken);

    Task<BillingOutcome<Tcms.Http.Contract.InvoiceDetail>> IssueAsync(Guid userId, Guid invoiceId, CancellationToken cancellationToken);
}
