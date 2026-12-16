namespace Tcms.Tenancy.Persistence;

/// <summary>
/// The values of <c>company.status</c> — the Java <c>CompanyStatus</c>. Constants over the scaffolded <c>string</c>
/// column, as <see cref="OutboxStatus"/> is. There is deliberately no <c>ARCHIVED</c>.
/// </summary>
public static class CompanyStatus
{
    public const string Active = "ACTIVE";

    /// <summary>Reversible by policy. Jobs still run for a suspended company (see <see cref="Jobs.CompanyJobScope"/>).</summary>
    public const string Suspended = "SUSPENDED";
}
