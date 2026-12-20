using Tcms.Http.Contract;

namespace Tcms.Billing.Persistence;

/// <summary>
/// The Java <c>Invoice</c>'s factory and its one transition. There is no inverse: nothing unissues an invoice. The four issued
/// columns move together, which <c>ck_invoice_issued</c> requires.
/// </summary>
public sealed partial class Invoice
{
    public bool IsDraft => Status == nameof(InvoiceStatus.DRAFT);

    public static Invoice Draft(
        Guid id,
        Guid companyId,
        Guid clientId,
        DateOnly periodStart,
        DateOnly periodEnd,
        string currency,
        int termsDays,
        Guid? billToId,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ClientId = clientId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = nameof(InvoiceStatus.DRAFT),
            Currency = currency,
            TermsDays = termsDays,
            BillToId = billToId,
            CreatedAt = now.UtcDateTime,
        };

    public void Issue(long seq, string number, decimal total, Guid issuedBy, DateTimeOffset now)
    {
        if (!IsDraft)
        {
            throw new InvalidOperationException("Only a draft is issued, and only once.");
        }

        Seq = seq;
        Number = number;
        TotalAmount = total;
        IssuedBy = issuedBy;
        IssuedAt = now.UtcDateTime;
        Status = nameof(InvoiceStatus.ISSUED);
        LockVersion++;
    }
}
