using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

/// <summary>
/// <see cref="TenancyServiceCollectionExtensions.AddTcmsTenancy"/> as the host wires it, over a connection
/// string nothing ever opens: these tests build models and SQL text, never a connection. The host's
/// <c>AddTcmsHttp()</c> seams (<see cref="TimeProvider"/>, <see cref="IIdGenerator"/>) and an empty configuration
/// stand beside it.
/// </summary>
internal static class TenancyServices
{
    public const string NeverOpened = "Host=never.invalid;Database=tcms;Username=tcms_app";

    /// <summary>A port nothing listens on: the first query fails at once, with a connection refused.</summary>
    public const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_app;Timeout=2;Pooling=false";

    public static ServiceProvider Build(
        bool withProbeModule = true,
        string connectionString = NeverOpened,
        TimeProvider? time = null,
        Action<IServiceCollection>? customize = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = connectionString }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(time ?? TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(time ?? TimeProvider.System));
        services.AddTcmsTenancy();
        if (withProbeModule)
        {
            services.RegisterModule(typeof(ProbeRow).Assembly);
        }

        customize?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
