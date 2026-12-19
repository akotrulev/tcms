namespace Tcms.Billing.Persistence;

/// <summary>A recorded cost. It has no change: it is recorded, and removed.</summary>
public sealed partial class Expense
{
    public static Expense Create(
        Guid id,
        Guid companyId,
        Guid projectId,
        DateOnly incurredOn,
        string description,
        decimal amount,
        string currency,
        DateTimeOffset now) => new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            IncurredOn = incurredOn,
            Description = description,
            Amount = amount,
            Currency = currency,
            CreatedAt = now.UtcDateTime,
        };
}
