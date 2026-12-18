using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;

namespace Tcms.Execution;

public static class ExecutionServiceCollectionExtensions
{
    /// <summary>Adds the Java <c>execution</c> module: its twelve mappings on <c>TcmsDbContext</c>'s model.</summary>
    public static IServiceCollection AddTcmsExecution(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ExecutionServiceCollectionExtensions).Assembly);
        return services;
    }
}
