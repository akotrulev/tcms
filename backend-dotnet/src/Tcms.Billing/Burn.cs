using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>How much of a ceiling is spent (plan 032 D5).</summary>
internal static class Burn
{
    /// <summary>
    /// Approved hours over an hours ceiling, or their price over a money one, as a percentage at one place and never capped at 100.
    /// Null means unknown, not zero: a money budget whose hours cannot be priced, or are priced in another currency than the budget.
    /// </summary>
    public static decimal? Percent(BudgetBasis basis, decimal ceiling, string? currency, decimal approvedHours, Money? priced)
    {
        decimal spent;
        if (basis == BudgetBasis.HOURS)
        {
            spent = approvedHours;
        }
        else if (priced is null || priced.Currency != currency)
        {
            return null;
        }
        else
        {
            spent = priced.Amount;
        }

        // The column refuses a zero ceiling; a division by zero here would be a 500 on the one path an engineer may call.
        return ceiling == 0 ? null : TcmsDecimal.DivideHalfUp(spent * 100m, ceiling, 1);
    }
}
