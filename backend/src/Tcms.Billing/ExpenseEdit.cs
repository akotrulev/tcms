namespace Tcms.Billing;

/// <summary>A cost that may be recorded. A negative amount is a credit note; only zero is no cost.</summary>
internal sealed record ExpenseEdit(Guid ProjectId, DateOnly IncurredOn, string Description, decimal Amount, string Currency)
{
    private const int MaxDescription = 500;
    private const string Zero = "An expense of zero is not a cost.";

    /// <summary>The first thing wrong with the body, or the edit. One of the two is null.</summary>
    public static (ExpenseEdit? Edit, Refusal? Refusal) Validate(ExpenseBody body)
    {
        if (body.ProjectId is not { } projectId)
        {
            return (null, new("projectId", "An expense belongs to a project."));
        }

        if (body.IncurredOn is not { } incurredOn)
        {
            return (null, new("incurredOn", "An expense needs a date."));
        }

        if (string.IsNullOrWhiteSpace(body.Description))
        {
            return (null, new("description", "An expense needs a description."));
        }

        var description = body.Description.Trim();
        if (description.Length > MaxDescription)
        {
            return (null, new("description", $"A description is at most {MaxDescription} characters."));
        }

        if (body.Amount is not { } sent || sent == 0)
        {
            return (null, new("amount", Zero));
        }

        if (!ColumnValues.TryTwoPlaces(sent, ColumnValues.MaxAmount, out var amount))
        {
            return (null, new("amount", "An expense is at most 999999999999.99."));
        }

        // Under half a cent either way is stored as zero, which the column refuses.
        if (amount == 0)
        {
            return (null, new("amount", Zero));
        }

        return ColumnValues.IsCurrency(body.Currency)
            ? (new(projectId, incurredOn, description, amount, body.Currency!), null)
            : (null, new("currency", "A currency is a three-letter ISO 4217 code, upper case."));
    }
}
