using Tcms.Provisioning;
using Tcms.Tenancy;

namespace Tcms.Server.Seeding;

/// <summary>
/// Creates every company <see cref="DemoSeedPlan"/> describes (the Java <c>DemoDataSeeder.seed</c>): provisions it, then seeds
/// the rest in one scope entered in that company.
/// </summary>
/// <remarks>Provisioning opens its own scope, on the connection <c>provision-company</c> uses, and tops an existing company up.</remarks>
public sealed partial class DemoDataSeeder(
    ICompanyProvisioning provisioning, ChildScopes scopes, ILogger<DemoDataSeeder> logger)
{
    /// <param name="force">Add content to a project that already holds some. Off, a re-run is a top-up.</param>
    public async Task<DemoSeedReport> SeedAsync(bool force, CancellationToken cancellationToken)
    {
        var report = new DemoSeedReport();
        foreach (var spec in DemoSeedPlan.Companies)
        {
            var label = $"{spec.DisplayName}  ({spec.Slug})";
            var provisioned = await provisioning.ProvisionAsync(
                ProvisionCompanyRequest.Create(spec.Slug, spec.DisplayName, spec.AdminEmail, spec.AdminName, null),
                cancellationToken);
            LogSeeding(provisioned.CompanyId);
            report.Line(label, provisioned.CompanyCreated ? "company created" : "company already existed");

            await scopes.InCompanyAsync(provisioned.CompanyId, async services =>
            {
                // Before anything is filled: the module services refuse a company that has them off.
                await services.GetRequiredService<IDemoStore>().SwitchAllModulesOnAsync(cancellationToken);
                await services.GetRequiredService<DemoCompanySeeder>()
                    .SeedAsync(spec, provisioned, force, report, label, cancellationToken);
                return report;
            });
        }

        return report;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Seeding demo company {CompanyId}")]
    private partial void LogSeeding(Guid companyId);
}
