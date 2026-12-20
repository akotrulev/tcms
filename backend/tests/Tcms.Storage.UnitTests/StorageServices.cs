using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// <see cref="StorageServiceCollectionExtensions.AddTcmsStorage"/> as the host wires it: beside
/// <c>AddTcmsTenancy()</c> and the <c>AddTcmsHttp()</c> seams it expects, over <paramref name="settings"/> as the
/// configuration and a connection string nothing opens.
/// </summary>
internal static class StorageServices
{
    public static ServiceProvider Build(IDictionary<string, string?> settings)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddTcmsStorage();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public static Dictionary<string, string?> Roots(string root) => new()
    {
        ["Storage:Evidence:Root"] = Path.Combine(root, "evidence"),
        ["Storage:Reports:Root"] = Path.Combine(root, "reports"),
        ["Storage:RawReports:Root"] = Path.Combine(root, "raw-reports"),
    };

    public static StorageOptions OptionsAt(string root) => new()
    {
        Evidence = new StorageRootOptions { Root = Path.Combine(root, "evidence") },
        Reports = new StorageRootOptions { Root = Path.Combine(root, "reports") },
        RawReports = new StorageRootOptions { Root = Path.Combine(root, "raw-reports") },
    };
}
