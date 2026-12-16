using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Project.Pending;
using Tcms.Tenancy;

namespace Tcms.Project;

public static class ProjectServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>project</c> module's mappings (<c>project</c>, its settings and repositories, <c>case_status</c>, classification and the four review tables) to <c>TcmsDbContext</c>'s model.
    /// </summary>
    /// <remarks>
    /// <see cref="IProjectKeys"/> is plan 026 Q5's <see cref="PendingProjectKeys"/>, answering
    /// <see cref="NotImplementedException"/> ("B7"), so its acceptance tests resolve it today; B7 replaces the registration.
    /// </remarks>
    public static IServiceCollection AddTcmsProject(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProjectServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IProjectKeys, PendingProjectKeys>();
        return services;
    }
}
