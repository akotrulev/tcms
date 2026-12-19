using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>A card body that may be written. The schema's checks hold the same shape for every other writer.</summary>
internal sealed record RateCardEdit(string Currency, IReadOnlyList<Rung> Entries)
{
    /// <summary>The first thing wrong with the body, or the edit. One of the two is null.</summary>
    public static (RateCardEdit? Edit, Refusal? Refusal) Validate(RateCardBody body)
    {
        if (!ColumnValues.IsCurrency(body.Currency))
        {
            return (null, new("currency", "A currency is a three-letter ISO 4217 code, upper case."));
        }

        var sent = body.Entries ?? [];
        var rungs = new List<Rung>(sent.Count);
        for (var index = 0; index < sent.Count; index++)
        {
            var (rung, wrong) = ValidateEntry(sent[index]);
            if (rung is null)
            {
                return (null, new("entries", $"Entry {index + 1}: {wrong}"));
            }

            rungs.Add(rung);
        }

        return (new(body.Currency!, rungs), null);
    }

    private static (Rung? Rung, string? Wrong) ValidateEntry(RateCardEntryBody? entry)
    {
        if (entry?.Scope is null)
        {
            return (null, "an entry needs a scope.");
        }

        if (entry.EffectiveFrom is not { } effectiveFrom)
        {
            return (null, "an entry needs an effective date.");
        }

        if (entry.HourlyRate is not { } sent || sent < 0)
        {
            return (null, "an hourly rate cannot be negative.");
        }

        if (!ColumnValues.TryTwoPlaces(sent, ColumnValues.MaxRate, out var rate))
        {
            return (null, "an hourly rate is at most 9999999999.99.");
        }

        var scope = Enum.Parse<RateCardScope>(entry.Scope);
        return scope switch
        {
            RateCardScope.PERSON when entry.PersonId is null => (null, "a PERSON entry has to name a person."),
            RateCardScope.ROLE when entry.RoleId is null => (null, "a ROLE entry has to name a role."),
            _ => (
                new(
                    scope,
                    scope == RateCardScope.PERSON ? entry.PersonId : null,
                    scope == RateCardScope.ROLE ? entry.RoleId : null,
                    rate,
                    effectiveFrom),
                null),
        };
    }
}
