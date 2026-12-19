namespace Tcms.Billing;

/// <summary>One invoice of a client, as the client's table reads it.</summary>
internal sealed record RaisedInvoice(
    Guid Id, DateOnly PeriodStart, DateOnly PeriodEnd, string Status, string? Number, string Currency, DateTime? IssuedAt);
