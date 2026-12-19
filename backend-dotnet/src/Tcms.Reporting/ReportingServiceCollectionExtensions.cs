using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Reporting;

public static class ReportingServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>reporting</c> module: its three mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsReporting(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ReportingServiceCollectionExtensions).Assembly);
        return services;
    }
}
