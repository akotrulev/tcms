namespace Tcms.Billing.Persistence;

/// <summary>The Java <c>Budget</c>'s factory and its replacement.</summary>
public sealed partial class Budget
{
    public static Budget Create(
        Guid id, Guid companyId, Guid projectId, string basis, decimal amount, string? currency, DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Basis = basis,
            Amount = amount,
            Currency = currency,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>Replaces the ceiling. The currency is set even to null: a budget moved to hours must lose its currency.</summary>
    public void Apply(string basis, decimal amount, string? currency, DateTimeOffset now)
    {
        Basis = basis;
        Amount = amount;
        Currency = currency;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
