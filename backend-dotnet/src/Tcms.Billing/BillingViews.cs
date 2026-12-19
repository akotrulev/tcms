using MoneyView = Tcms.Http.Contract.Money;

namespace Tcms.Billing;

/// <summary>Figures and days as the generated contract types spell them; a <c>double</c> is filled here and nowhere earlier.</summary>
internal static class BillingViews
{
    /// <summary>A contract <c>date</c>, of which the generated converter writes the day alone.</summary>
    public static DateTimeOffset Day(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    /// <summary>A stored <c>timestamptz</c>, which is UTC.</summary>
    public static DateTimeOffset Instant(DateTime stored) => new(DateTime.SpecifyKind(stored, DateTimeKind.Utc));

    public static MoneyView Money(Money money) => new(decimal.ToDouble(money.Amount), money.Currency);
}
