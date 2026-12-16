using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Project;

public static class ProjectServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>project</c> module's mappings (<c>project</c>, its settings and repositories, <c>case_status</c>, classification and the four review tables) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    public static IServiceCollection AddTcmsProject(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProjectServiceCollectionExtensions).Assembly);
        return services;
    }
}
