namespace Tcms.Tenancy.Persistence;

/// <summary>The Java <c>Company</c>'s factory. Suspending and renaming arrive with the surface that does them.</summary>
public sealed partial class Company
{
    /// <summary>A new client company, ACTIVE and unbranded. The slug never changes afterwards.</summary>
    public static Company Provision(Guid id, string slug, string displayName, DateTimeOffset now) =>
        new()
        {
            Id = id,
            Slug = slug,
            DisplayName = displayName,
            Status = CompanyStatus.Active,
            Settings = "{}",
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };
}
