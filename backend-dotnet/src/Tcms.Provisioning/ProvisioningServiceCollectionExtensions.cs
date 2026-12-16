using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Provisioning;

public static class ProvisioningServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>provisioning</c> module. It owns no table, but its assembly is registered as a model module like
    /// every other module's, so a mapping it declares later joins <c>TcmsDbContext</c>'s model without a change here.
    /// </summary>
    public static IServiceCollection AddTcmsProvisioning(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProvisioningServiceCollectionExtensions).Assembly);
        return services;
    }
}
