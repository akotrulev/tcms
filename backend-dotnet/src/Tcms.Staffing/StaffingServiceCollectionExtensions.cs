using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Staffing;

public static class StaffingServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>staffing</c> module: its five mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsStaffing(this IServiceCollection services)
    {
        services.RegisterModule(typeof(StaffingServiceCollectionExtensions).Assembly);
        return services;
    }
}
