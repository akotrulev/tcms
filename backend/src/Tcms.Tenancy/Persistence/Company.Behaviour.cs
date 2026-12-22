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

    /// <summary>Sets the four module switches. Billing without Time and Clients is refused by <c>ck_company_billing_needs</c>.</summary>
    public void SwitchModules(ModuleSwitches switches, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(switches);
        TimeEnabled = switches.Time;
        StaffingEnabled = switches.Staffing;
        ClientsEnabled = switches.Clients;
        BillingEnabled = switches.Billing;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
