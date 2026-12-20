using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

/// <summary>The scope's id is the existing company's, or the new one's, decided before the scope opens.</summary>
internal sealed class CompanyProvisioning(CompanyLookup companies, ChildScopes scopes, IIdGenerator ids) : ICompanyProvisioning
{
    public async Task<ProvisionCompanyResult> ProvisionAsync(ProvisionCompanyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var existing = await companies.BySlugAsync(request.Slug, cancellationToken);
        return await scopes.InCompanyAsync(
            existing?.Id ?? ids.NewId(),
            services => services.GetRequiredService<CompanyProvisioningService>().ProvisionAsync(request, cancellationToken));
    }
}
