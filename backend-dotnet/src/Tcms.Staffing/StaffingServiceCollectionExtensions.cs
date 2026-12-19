using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Staffing;

public static class StaffingServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>staffing</c> module: its five mappings on <c>TcmsDbContext</c>'s model and its services. The
    /// <c>IProjectAccess</c> and <c>IPeopleDirectory</c> it consumes are <c>Tcms.Identity</c>'s.
    /// </summary>
    public static IServiceCollection AddTcmsStaffing(this IServiceCollection services)
    {
        services.RegisterModule(typeof(StaffingServiceCollectionExtensions).Assembly);
        services.AddScoped<ProjectScope>();
        services.AddScoped<TimeFacts>();
        services.AddScoped<CapacityReader>();
        services.AddScoped<StaffingService>();
        services.AddScoped<ProfileService>();
        services.AddScoped<AbsenceService>();
        services.AddScoped<AllocationService>();
        return services;
    }
}
