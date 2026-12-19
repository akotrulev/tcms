using Microsoft.Extensions.DependencyInjection;
using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Crm;

public static class CrmServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>crm</c> module: its two mappings on <c>TcmsDbContext</c>'s model, its services, and the
    /// <see cref="IClientDirectory"/> the other modules ask. The <see cref="IProjectAccess"/> and <see cref="IPeopleDirectory"/> it
    /// consumes are <c>Tcms.Identity</c>'s, the <see cref="IProjectViews"/> <c>Tcms.Project</c>'s.
    /// </summary>
    public static IServiceCollection AddTcmsCrm(this IServiceCollection services)
    {
        services.RegisterModule(typeof(CrmServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<ClientService>();
        services.AddScoped<IClientService>(provider => provider.GetRequiredService<ClientService>());
        services.AddScoped<ProjectClientService>();
        services.AddScoped<IProjectClientService>(provider => provider.GetRequiredService<ProjectClientService>());
        services.AddScoped<IClientDirectory, CrmClientDirectory>();
        return services;
    }
}
