using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Work;

public static class WorkServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>work</c> module: its annotation mapping on <c>TcmsDbContext</c>'s model, the boards and the caller's
    /// annotations.
    /// </summary>
    public static IServiceCollection AddTcmsWork(this IServiceCollection services)
    {
        services.RegisterModule(typeof(WorkServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<BoardFacts>();
        services.AddScoped<AnnotationService>();
        services.AddScoped<BoardService>();
        return services;
    }
}
