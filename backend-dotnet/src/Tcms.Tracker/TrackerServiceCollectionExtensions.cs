using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Tenancy;
using Tcms.Tracker.Pending;

namespace Tcms.Tracker;

public static class TrackerServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>tracker</c> module: its sixteen mappings on <c>TcmsDbContext</c>'s model, and stand-ins for the services
    /// not ported yet.
    /// </summary>
    public static IServiceCollection AddTcmsTracker(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TrackerServiceCollectionExtensions).Assembly);
        services.TryAddScoped<IIssueFactProjection, PendingIssueFactProjection>();
        services.TryAddScoped<IDocLinkProjection, PendingDocLinkProjection>();
        return services;
    }
}
