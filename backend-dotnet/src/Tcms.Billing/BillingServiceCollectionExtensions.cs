using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Billing;

public static class BillingServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>billing</c> module: its seven mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsBilling(this IServiceCollection services)
    {
        services.RegisterModule(typeof(BillingServiceCollectionExtensions).Assembly);
        return services;
    }
}
