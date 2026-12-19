namespace Tcms.Billing;

/// <summary><c>InvoiceDraftInput</c> with every member nullable, so that an absent one is answered under its own field.</summary>
internal sealed record InvoiceDraftBody(Guid? ClientId, DateOnly? PeriodStart, DateOnly? PeriodEnd, int? TermsDays);
