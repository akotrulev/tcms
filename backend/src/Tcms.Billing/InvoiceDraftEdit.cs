namespace Tcms.Billing;

/// <summary>
/// The period and terms a draft may be raised with. The client is checked before this, and by the service: whether it exists is not
/// something the body says.
/// </summary>
internal sealed record InvoiceDraftEdit(DateOnly PeriodStart, DateOnly PeriodEnd, int TermsDays)
{
    /// <summary>The contract declares no <c>default:</c>, so the server's own is applied here.</summary>
    private const int DefaultTermsDays = 30;

    /// <summary>The first thing wrong with the body, or the edit. One of the two is null.</summary>
    public static (InvoiceDraftEdit? Edit, Refusal? Refusal) Validate(InvoiceDraftBody body)
    {
        if (body.PeriodStart is not { } start || body.PeriodEnd is not { } end)
        {
            return (null, new("periodStart", "An invoice covers a period, so it needs both dates."));
        }

        if (end < start)
        {
            return (null, new("periodEnd", "A period cannot end before it starts."));
        }

        return body.TermsDays < 0
            ? (null, new("termsDays", "Payment terms cannot be negative."))
            : (new(start, end, body.TermsDays ?? DefaultTermsDays), null);
    }
}
