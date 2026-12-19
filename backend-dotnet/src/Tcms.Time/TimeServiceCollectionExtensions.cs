using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Time;

public static class TimeServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>time</c> module: its three mappings on <c>TcmsDbContext</c>'s model and its services. The
    /// <c>IProjectAccess</c> and <c>IPeopleDirectory</c> it consumes are <c>Tcms.Identity</c>'s.
    /// </summary>
    public static IServiceCollection AddTcmsTime(this IServiceCollection services)
    {
        services.RegisterModule(typeof(TimeServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<IssueFacts>();
        services.AddScoped<TimesheetViews>();
        services.AddScoped<RollupService>();
        services.AddScoped<TimeEntryService>();
        services.AddScoped<ITimeEntryService>(provider => provider.GetRequiredService<TimeEntryService>());
        services.AddScoped<TimesheetService>();
        services.AddScoped<ITimesheetService>(provider => provider.GetRequiredService<TimesheetService>());
        return services;
    }
}
