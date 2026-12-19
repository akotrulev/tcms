using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Tracker;

public static class TrackerServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>tracker</c> module: its sixteen mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsTracker(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TrackerServiceCollectionExtensions).Assembly);
        return services;
    }
}
