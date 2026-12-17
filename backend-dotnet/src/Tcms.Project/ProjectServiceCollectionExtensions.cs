using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Project.Pending;
using Tcms.Tenancy;

namespace Tcms.Project;

public static class ProjectServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>project</c> module: its mappings (<c>project</c>, its settings and repositories, <c>case_status</c>,
    /// classification and the four review tables) on <c>TcmsDbContext</c>'s model, its services, and the issue-key allocator.
    /// </summary>
    /// <remarks>
    /// <see cref="IClientDirectory"/> is <see cref="PendingClientDirectory"/> (<see cref="NotImplementedException"/> "032")
    /// until plan 032 registers <c>crm</c>'s; it is asked only about a project that names a client.
    /// <see cref="ITrackerBindingDirectory"/> is <see cref="PendingTrackerBindingDirectory"/> ("029") until plan 029 registers
    /// <c>integration</c>'s. <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> are resolved as
    /// <c>IEnumerable&lt;T&gt;</c> and none is registered here: plans 027–029 add one per subject type. The
    /// <see cref="IProjectAccess"/>, <see cref="IPeopleDirectory"/> and <see cref="ITeamDirectory"/> it consumes are
    /// <c>Tcms.Identity</c>'s.
    /// </remarks>
    public static IServiceCollection AddTcmsProject(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProjectServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IProjectKeys, ProjectKeys>();
        services.TryAddScoped<IClientDirectory, PendingClientDirectory>();
        services.TryAddScoped<ITrackerBindingDirectory, PendingTrackerBindingDirectory>();
        services.AddScoped<ProjectGate>();
        services.AddScoped<ProjectService>();
        services.AddScoped<ProjectWriteService>();
        services.AddScoped<ProjectConfigurationService>();
        services.AddScoped<IProjectClassification, ProjectClassification>();
        services.AddScoped<ClassificationValueWriteService>();
        services.AddScoped<ProjectSettingsService>();
        services.AddScoped<ProjectRepoService>();
        services.AddScoped<ReviewService>();
        services.AddScoped<IReviewLadder>(provider => provider.GetRequiredService<ReviewService>());
        return services;
    }
}
