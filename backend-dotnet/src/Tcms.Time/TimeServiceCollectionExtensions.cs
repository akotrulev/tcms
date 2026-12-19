using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Time;

public static class TimeServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>time</c> module: its three mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsTime(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TimeServiceCollectionExtensions).Assembly);
        return services;
    }
}
