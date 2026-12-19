using Tcms.Http;

namespace Tcms.Billing;

/// <summary>
/// The grouping of a draft's hours into lines (plan 032 D5). Priced an entry at a time, because the rate depends on who logged the
/// hour and when. Lines are by project name, then rate descending, then scope name, so that two reads of one draft never render
/// them in two orders; a line's amount is its rate times its hours, rounded HALF_UP to two places.
/// </summary>
internal static class InvoiceLines
{
    /// <param name="card">The client's card, or null when it has been deleted since the draft was raised: nothing has a rate.</param>
    public static DraftPricing Price(
        IReadOnlyList<ApprovedEntry> draftable,
        PricedCard? card,
        HeldRoles held,
        IReadOnlyDictionary<Guid, string> projectNames)
    {
        var priced = new List<(LineKey Key, ApprovedEntry Entry)>(draftable.Count);
        var unpriced = new List<ApprovedEntry>();
        foreach (var entry in draftable)
        {
            var rung = card is null
                ? null
                : PricingService.RateFor(card.Entries, held, entry.PersonId, entry.ProjectId, entry.SpentOn);
            if (rung is null)
            {
                unpriced.Add(entry);
                continue;
            }

            var key = new LineKey(entry.ProjectId, rung.Scope, rung.PersonId, rung.RoleId, TcmsDecimal.HalfUp(rung.Rate, 2));
            priced.Add((key, entry));
        }

        DraftLine[] lines =
        [
            .. priced
                .GroupBy(pair => pair.Key, pair => pair.Entry)
                .OrderBy(line => projectNames.GetValueOrDefault(line.Key.ProjectId, string.Empty), StringComparer.Ordinal)
                .ThenByDescending(line => line.Key.Rate)
                .ThenBy(line => line.Key.Scope.ToString(), StringComparer.Ordinal)
                .Select(line => Line(line.Key, [.. line])),
        ];
        return new DraftPricing(lines, unpriced);
    }

    private static DraftLine Line(LineKey key, IReadOnlyList<ApprovedEntry> entries)
    {
        var hours = entries.Sum(entry => entry.Hours);
        return new DraftLine(key, hours, TcmsDecimal.HalfUp(key.Rate * hours, 2), entries);
    }
}
