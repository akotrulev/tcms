using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Tenancy;

namespace Tcms.Project;

public static class ProjectServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>project</c> module: its mappings (<c>project</c>, its settings and repositories, <c>case_status</c>,
    /// classification and the four review tables) on <c>TcmsDbContext</c>'s model, its services, and the issue-key allocator.
    /// </summary>
    /// <remarks>
    /// <see cref="IClientDirectory"/> is <c>Tcms.Crm</c>'s and none is registered here.
    /// <see cref="ITrackerBindingDirectory"/> is <c>Tcms.Integration</c>'s and none is registered here.
    /// <see cref="IReviewSubjectDirectory"/> and <see cref="IReviewImpactSource"/> are resolved as
    /// <c>IEnumerable&lt;T&gt;</c> and none is registered here: plans 027–029 add one per subject type. The
    /// <see cref="IProjectAccess"/>, <see cref="IPeopleDirectory"/> and <see cref="ITeamDirectory"/> it consumes are
    /// <c>Tcms.Identity</c>'s.
    /// </remarks>
    public static IServiceCollection AddTcmsProject(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ProjectServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IProjectKeys, ProjectKeys>();
        services.AddScoped<ProjectGate>();
        services.AddScoped<ProjectService>();
        services.AddScoped<IProjectViews>(provider => provider.GetRequiredService<ProjectService>());
        services.AddScoped<ProjectWriteService>();
        services.AddScoped<IProjectWriteService>(provider => provider.GetRequiredService<ProjectWriteService>());
        services.AddScoped<ProjectConfigurationService>();
        services.AddScoped<IProjectClassification, ProjectClassification>();
        services.AddScoped<ClassificationValueWriteService>();
        services.AddScoped<IClassificationValueWriteService>(provider => provider.GetRequiredService<ClassificationValueWriteService>());
        services.AddScoped<ProjectSettingsService>();
        services.AddScoped<IProjectSettingsService>(provider => provider.GetRequiredService<ProjectSettingsService>());
        services.AddScoped<IReleaseAreaLimits>(provider => provider.GetRequiredService<ProjectSettingsService>());
        services.AddScoped<ProjectRepoService>();
        services.AddScoped<IProjectRepositories>(provider => provider.GetRequiredService<ProjectRepoService>());
        services.AddScoped<ReviewService>();
        services.AddScoped<IReviewLadder>(provider => provider.GetRequiredService<ReviewService>());
        services.AddScoped<IReviewWriteService>(provider => provider.GetRequiredService<ReviewService>());
        return services;
    }
}
