namespace Tcms.Billing.Persistence;

/// <summary>The Java <c>RateCard</c>'s factory and its one change. The client is set once: moving a card would reprice two clients.</summary>
public sealed partial class RateCard
{
    public static RateCard Create(Guid id, Guid companyId, Guid clientId, string currency, DateTimeOffset now) => new()
    {
        Id = id,
        CompanyId = companyId,
        ClientId = clientId,
        Currency = currency,
        CreatedAt = now.UtcDateTime,
        UpdatedAt = now.UtcDateTime,
    };

    /// <summary>The card's own fields on a replacement; its entries are replaced beside it.</summary>
    public void Apply(string currency, DateTimeOffset now)
    {
        Currency = currency;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
