using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Tcms.Execution.Pending;
using Tcms.Tenancy;

namespace Tcms.Execution;

public static class ExecutionServiceCollectionExtensions
{
    /// <summary>
    /// Adds the Java <c>execution</c> module: its twelve mappings on <c>TcmsDbContext</c>'s model. <see cref="ICaseFacts"/> is
    /// pending until plan 028 B2, <see cref="IPlanStatistics"/> and <see cref="ISuiteHistory"/> until B7, <see cref="IRunScheduleFiring"/>
    /// until B9.
    /// </summary>
    public static IServiceCollection AddTcmsExecution(this IServiceCollection services)
    {
        services.RegisterModule(typeof(ExecutionServiceCollectionExtensions).Assembly);
        services.TryAddScoped<ICaseFacts, PendingCaseFacts>();
        services.TryAddScoped<IPlanStatistics, PendingPlanStatistics>();
        services.TryAddScoped<ISuiteHistory, PendingSuiteHistory>();
        services.TryAddScoped<IRunScheduleFiring, PendingRunScheduleFiring>();
        return services;
    }
}
