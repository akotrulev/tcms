using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Crm;

public static class CrmServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>crm</c> module: its two mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsCrm(this IServiceCollection services)
    {
        services.RegisterModule(typeof(CrmServiceCollectionExtensions).Assembly);
        return services;
    }
}
