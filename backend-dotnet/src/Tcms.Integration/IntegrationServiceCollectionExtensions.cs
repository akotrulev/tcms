using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Integration;

public static class IntegrationServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>integration</c> module: its six mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsIntegration(this IServiceCollection services) =>
        services.RegisterModule(typeof(IntegrationServiceCollectionExtensions).Assembly);
}
