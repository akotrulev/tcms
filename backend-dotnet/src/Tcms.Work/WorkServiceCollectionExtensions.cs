using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Work;

public static class WorkServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>work</c> module: its annotation mapping on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsWork(this IServiceCollection services)
    {
        services.RegisterModule(typeof(WorkServiceCollectionExtensions).Assembly);
        return services;
    }
}
