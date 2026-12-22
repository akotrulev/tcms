using System.Data.Common;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.Tenancy.Jobs;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy;

public static class TenancyServiceCollectionExtensions
{
    /// <summary>
    /// The company context and the API-token context, <see cref="TcmsDbContext"/> over the <c>tcms_app</c> pool with the company
    /// interceptor and <see cref="AfterCommit"/>, <see cref="ChildScopes"/>, the outbox (producer, dispatcher, its hosted loop and <see cref="OutboxOptions"/> from
    /// <c>Tcms:Outbox</c>, validated on start), the company job scope, display keys and <see cref="ICompanyModules"/>, and Npgsql's spans (named by
    /// <see cref="NpgsqlSpanNames"/>) and metrics for <c>AddTcmsTelemetry()</c>'s providers. Reads
    /// <see cref="TcmsConnectionStrings.App"/>, which the host binds and validates. Expects <see cref="TimeProvider"/>
    /// and <c>IIdGenerator</c> from <c>AddTcmsHttp()</c>.
    /// </summary>
    public static IServiceCollection AddTcmsTenancy(this IServiceCollection services)
    {
        services.AddScoped<CompanyContext>();
        services.AddScoped<ICompanyContext>(provider => provider.GetRequiredService<CompanyContext>());
        services.AddScoped<TokenContext>();
        services.AddScoped<ITokenContext>(provider => provider.GetRequiredService<TokenContext>());
        services.AddScoped<CompanyConnectionInterceptor>();
        services.AddScoped<AfterCommit>();
        services.TryAddSingleton<ChildScopes>();
        services.AddSingleton(provider =>
            new NpgsqlDataSourceBuilder(provider.GetRequiredService<IOptions<TcmsConnectionStrings>>().Value.App)
                .ConfigureTracing(tracing => tracing
                    .ConfigureCommandSpanNameProvider(NpgsqlSpanNames.ForCommand)
                    .ConfigureBatchSpanNameProvider(NpgsqlSpanNames.ForBatch))
                .Build());
        services.AddSingleton<DbDataSource>(provider => provider.GetRequiredService<NpgsqlDataSource>());
        services.AddDbContext<TcmsDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            .AddInterceptors(
                provider.GetRequiredService<CompanyConnectionInterceptor>(), provider.GetRequiredService<AfterCommit>())
            .ReplaceService<IModelCacheKeyFactory, TcmsModelCacheKeyFactory>());
        services.RegisterModule(typeof(TcmsDbContext).Assembly);
        services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<OutboxOptions>, OutboxOptionsValidator>();
        services.AddScoped<IOutbox, Outbox>();
        services.AddScoped<OutboxLedger>();
        services.AddScoped<OutboxDispatcher>();
        services.AddSingleton<CompanyJobScope>();
        services.AddHostedService<OutboxDispatcherService>();
        services.AddScoped<IDisplayKeys, DisplayKeys>();
        services.AddScoped<ICompanyModules, CompanyModules>();
        services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddNpgsql());
        services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddNpgsqlInstrumentation());
        return services;
    }

    /// <summary>
    /// Registers <typeparamref name="THandler"/> (scoped) as a handler of <paramref name="eventType"/>, reading each
    /// payload as <typeparamref name="TEvent"/>. Several handlers of one type all receive every event of it.
    /// </summary>
    public static IServiceCollection AddOutboxHandler<TEvent, THandler>(this IServiceCollection services, string eventType)
        where TEvent : notnull
        where THandler : class, IOutboxHandler<TEvent>
    {
        services.TryAddScoped<THandler>();
        return services.AddOutboxHandler<TEvent>(eventType, typeof(THandler), provider => provider.GetRequiredService<THandler>());
    }

    /// <summary>
    /// Registers a handler of <paramref name="eventType"/> that <paramref name="resolve"/> makes from the handler's
    /// own scope — for a handler that is not a plain service registration.
    /// </summary>
    public static IServiceCollection AddOutboxHandler<TEvent>(
        this IServiceCollection services, string eventType, Type handlerType, Func<IServiceProvider, IOutboxHandler<TEvent>> resolve)
        where TEvent : notnull
    {
        ArgumentNullException.ThrowIfNull(handlerType);
        ArgumentNullException.ThrowIfNull(resolve);
        services.AddSingleton<OutboxHandlerRegistration>(new OutboxHandlerRegistration<TEvent>(eventType, handlerType, resolve));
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
