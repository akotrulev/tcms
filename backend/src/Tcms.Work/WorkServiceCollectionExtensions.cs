using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Work.Home;

namespace Tcms.Work;

public static class WorkServiceCollectionExtensions
{
    /// <summary>
    /// Adds the <c>work</c> module: its mappings on <c>TcmsDbContext</c>'s model, the boards, the caller's annotations and
    /// Home.
    /// </summary>
    public static IServiceCollection AddTcmsWork(this IServiceCollection services)
    {
        services.RegisterModule(typeof(WorkServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<BoardFacts>();
        services.AddScoped<AnnotationService>();
        services.AddScoped<BoardService>();
        services.AddScoped<NeedsYouFacts>();
        services.AddScoped<NeedsYouService>();
        services.AddScoped<TodayFacts>();
        services.AddScoped<TodayService>();
        services.AddScoped<ActivityFacts>();
        services.AddScoped<ActivityService>();
        services.AddScoped<ShareFacts>();
        services.AddScoped<AiShareService>();
        services.AddScoped<DigestService>();
        return services;
    }
}
