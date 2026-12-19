using System.Globalization;

namespace Tcms.Billing;

/// <summary>
/// <c>INV-2026-041</c> (019 D-k, plan 032 D4). The year is the year of issue in UTC, not of the period: an invoice for December
/// raised in January is a January invoice. Three digits, and more once a company outgrows them. The sequence is <c>MAX(seq) + 1</c>
/// of the company; gaps are allowed.
/// </summary>
internal static class InvoiceNumbers
{
    public static string Render(DateTimeOffset issuedAt, long seq) =>
        string.Create(CultureInfo.InvariantCulture, $"INV-{issuedAt.UtcDateTime.Year}-{seq:000}");
}
