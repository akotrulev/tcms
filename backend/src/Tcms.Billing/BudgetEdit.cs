using Tcms.Http.Contract;

namespace Tcms.Billing;

/// <summary>A validated ceiling: money carries a currency and hours carry none.</summary>
internal sealed record BudgetEdit(BudgetBasis Basis, decimal Amount, string? Currency)
{
    /// <summary>The first thing wrong with the body, or the edit. One of the two is null.</summary>
    public static (BudgetEdit? Edit, Refusal? Refusal) Validate(BudgetBody body)
    {
        if (body.Basis is null)
        {
            return (null, new("basis", "A budget needs a basis."));
        }

        var basis = Enum.Parse<BudgetBasis>(body.Basis);
        if (body.Amount is not { } sent || sent <= 0)
        {
            return (null, new("amount", MoreThanZero));
        }

        if (!ColumnValues.TryTwoPlaces(sent, ColumnValues.MaxAmount, out var amount))
        {
            return (null, new("amount", "A budget is at most 999999999999.99."));
        }

        // A figure under half a cent is stored as zero, which the column refuses.
        if (amount == 0)
        {
            return (null, new("amount", MoreThanZero));
        }

        if (basis == BudgetBasis.MONEY && !ColumnValues.IsCurrency(body.Currency))
        {
            return (null, new("currency", "A budget in money needs a three-letter ISO 4217 currency code."));
        }

        if (basis == BudgetBasis.HOURS && !string.IsNullOrWhiteSpace(body.Currency))
        {
            return (null, new("currency", "A budget in hours has no currency."));
        }

        return (new(basis, amount, basis == BudgetBasis.MONEY ? body.Currency : null), null);
    }

    private const string MoreThanZero = "A budget has to be more than zero.";
}
