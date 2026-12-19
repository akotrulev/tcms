using System.Text.RegularExpressions;
using Tcms.Http;

namespace Tcms.Billing;

/// <summary>What a request's figures and currencies must be to fit this module's columns.</summary>
internal static partial class ColumnValues
{
    /// <summary><c>NUMERIC(12,2)</c>, an hourly rate.</summary>
    public const decimal MaxRate = 9_999_999_999.99m;

    /// <summary><c>NUMERIC(14,2)</c>, a budget or an expense.</summary>
    public const decimal MaxAmount = 999_999_999_999.99m;

    /// <summary>Three upper-case letters, the expression the three currency checks of the schema hold.</summary>
    public static bool IsCurrency(string? value) => value is not null && Currency().IsMatch(value);

    /// <summary>
    /// A request's number at the column's two places, or false when the column cannot hold it. The Java answered such a value with a
    /// database error.
    /// </summary>
    public static bool TryTwoPlaces(double sent, decimal max, out decimal value)
    {
        value = 0;

        // Checked as a double first: FromDouble throws outside decimal's range.
        if (!(Math.Abs(sent) <= (double)max + 1))
        {
            return false;
        }

        value = TcmsDecimal.HalfUp(TcmsDecimal.FromDouble(sent), 2);
        return Math.Abs(value) <= max;
    }

    // \z, not $: .NET's $ also matches before a trailing newline, and Java's matches() does not.
    [GeneratedRegex(@"\A[A-Z]{3}\z", RegexOptions.CultureInvariant)]
    private static partial Regex Currency();
}
