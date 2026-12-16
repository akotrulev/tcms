using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

public static class TenancyServiceCollectionExtensions
{
    /// <summary>
    /// The company context, <see cref="TcmsDbContext"/> over the <c>tcms_app</c> pool with the company
    /// interceptor, and the outbox and display-key seams. Reads <see cref="TcmsConnectionStrings.App"/>,
    /// which the host binds and validates.
    /// </summary>
    public static IServiceCollection AddTcmsTenancy(this IServiceCollection services)
    {
        services.AddScoped<CompanyContext>();
        services.AddScoped<ICompanyContext>(provider => provider.GetRequiredService<CompanyContext>());
        services.AddScoped<CompanyConnectionInterceptor>();
        services.AddSingleton(provider =>
            NpgsqlDataSource.Create(provider.GetRequiredService<IOptions<TcmsConnectionStrings>>().Value.App));
        services.AddSingleton<DbDataSource>(provider => provider.GetRequiredService<NpgsqlDataSource>());
        services.AddDbContext<TcmsDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            .AddInterceptors(provider.GetRequiredService<CompanyConnectionInterceptor>())
            .ReplaceService<IModelCacheKeyFactory, TcmsModelCacheKeyFactory>());
        services.RegisterModule(typeof(TcmsDbContext).Assembly);
        services.AddScoped<IOutbox, PendingOutbox>();
        services.AddScoped<IDisplayKeys, PendingDisplayKeys>();
        return services;
    }

    /// <summary>Adds <paramref name="moduleAssembly"/>'s entity configurations to <see cref="TcmsDbContext"/>'s model.</summary>
    public static IServiceCollection RegisterModule(this IServiceCollection services, Assembly moduleAssembly)
    {
        ArgumentNullException.ThrowIfNull(moduleAssembly);
        services.AddSingleton(new TcmsModelModule(moduleAssembly));
        return services;
    }
}
