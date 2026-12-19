using EntryRow = Tcms.Billing.Persistence.RateCardEntry;

namespace Tcms.Billing;

/// <summary>A card as pricing asks of it: the currency, and the rungs.</summary>
internal sealed record PricedCard(string Currency, IReadOnlyList<EntryRow> Entries);
