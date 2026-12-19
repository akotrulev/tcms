using System.Globalization;
using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>
/// One reason's hours that are on no line, or nothing when there are none: a zero row would draw a note about nothing. The detail
/// names the most hours first, the person somebody has to chase.
/// </summary>
internal static class ExclusionBuckets
{
    private const string Unresolved = "Unknown";

    public static ExcludedHours? Of(
        ExcludedHoursReason reason, IEnumerable<PersonHours> hours, IReadOnlyDictionary<Guid, string> names)
    {
        var byPerson = hours
            .GroupBy(row => row.PersonId)
            .Select(person => (Name: names.GetValueOrDefault(person.Key, Unresolved), Hours: person.Sum(row => row.Hours)))
            .ToList();
        var total = byPerson.Sum(person => person.Hours);
        if (total <= 0)
        {
            return null;
        }

        var detail = string.Join(
            " · ",
            byPerson
                .OrderByDescending(person => person.Hours)
                .ThenBy(person => person.Name, StringComparer.Ordinal)
                .Select(person => $"{person.Name} {Plain(person.Hours)}h"));
        return new ExcludedHours(detail, decimal.ToDouble(total), reason);
    }

    /// <summary>Without trailing zeros: <c>6.00</c> reads <c>6</c>, <c>7.50</c> reads <c>7.5</c>.</summary>
    private static string Plain(decimal hours) => hours.ToString("0.############################", CultureInfo.InvariantCulture);
}
