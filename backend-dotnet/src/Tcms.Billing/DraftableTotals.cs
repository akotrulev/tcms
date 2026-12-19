namespace Tcms.Billing;

/// <summary>
/// What a set of draftable hours is worth per currency, each priced at its own client's card: an hour with no card or no rate is in
/// no total. Summed exactly and rounded once, so two currencies are never added and nothing is converted (019 D-l, plan 032 D3).
/// </summary>
internal static class DraftableTotals
{
    public static IReadOnlyList<Money> Of(
        IReadOnlyList<ApprovedEntry> entries, IReadOnlyDictionary<Guid, PricedCard> cardByProject, HeldRoles held)
    {
        var sums = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (!cardByProject.TryGetValue(entry.ProjectId, out var card)
                || PricingService.RateFor(card.Entries, held, entry.PersonId, entry.ProjectId, entry.SpentOn) is not { } priced)
            {
                continue;
            }

            sums[card.Currency] = sums.GetValueOrDefault(card.Currency) + (priced.Rate * entry.Hours);
        }

        return ByCurrency(sums);
    }

    /// <summary>One figure per currency, by currency code, at two places.</summary>
    public static IReadOnlyList<Money> ByCurrency(SortedDictionary<string, decimal> sums) =>
        [.. sums.Select(sum => new Money(Tcms.Http.TcmsDecimal.HalfUp(sum.Value, 2), sum.Key))];
}
