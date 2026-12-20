using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// <see cref="AuthServiceCollectionExtensions.AddTcmsAuth"/> as the host wires it: beside <c>AddTcmsTenancy()</c>,
/// <c>AddTcmsIdentity()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens.
/// </summary>
internal static class AuthServices
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddTcmsStorage();
        services.AddTcmsIdentity();
        services.AddTcmsAuth();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
