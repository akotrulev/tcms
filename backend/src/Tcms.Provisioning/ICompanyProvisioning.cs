namespace Tcms.Provisioning;

/// <summary>
/// <c>provision-company</c>'s work from a caller that has no scope of its own: finds the company by slug, opens its scope and
/// tops it up. Public so the host's <c>seed-demo-data</c> provisions by the one path there is (plan 033 D14).
/// </summary>
public interface ICompanyProvisioning
{
    Task<ProvisionCompanyResult> ProvisionAsync(ProvisionCompanyRequest request, CancellationToken cancellationToken);
}
