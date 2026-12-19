using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning.UnitTests;

/// <summary>
/// <see cref="ProvisioningServiceCollectionExtensions.AddTcmsProvisioning"/> as a verb composes it: beside the modules it
/// uses and the <c>AddTcmsHttp()</c> seams they expect, over a connection string nothing opens.
/// </summary>
internal static class ProvisioningServices
{
    public const string NeverOpened = "Host=never.invalid;Database=tcms;Username=tcms_owner";

    /// <summary>A port nothing listens on: the first query fails at once, with a connection refused.</summary>
    public const string Refused = "Host=127.0.0.1;Port=1;Database=tcms;Username=tcms_owner;Timeout=2;Pooling=false";

    public static ServiceProvider Build(string connectionString = NeverOpened, Action<IServiceCollection>? customize = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = connectionString }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddTcmsStorage();
        services.AddTcmsProject();
        services.AddScoped(_ => Substitute.For<IClientDirectory>());
        services.AddTcmsIdentity();
        services.AddTcmsProvisioning();
        customize?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
