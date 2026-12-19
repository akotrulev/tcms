using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Reporting.UnitTests;

/// <summary>
/// <see cref="ReportingServiceCollectionExtensions.AddTcmsReporting"/> as the host wires it: beside <c>AddTcmsTenancy()</c>
/// and the <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. The people directory and the
/// project access are <c>Tcms.Identity</c>'s in the host, and the report store <c>Tcms.Storage</c>'s.
/// </summary>
internal static class ReportingServices
{
    public static ServiceProvider Build(params (string Key, string Value)[] settings) =>
        Services(settings).BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

    public static ServiceCollection Services(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => KeyValuePair.Create(setting.Key, (string?)setting.Value)))
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddSingleton(Substitute.For<IPeopleDirectory>());
        services.AddSingleton(Substitute.For<IProjectAccess>());
        services.AddSingleton(Substitute.For<IReportStore>());
        services.AddTcmsTenancy();
        services.AddTcmsReporting(configuration);
        return services;
    }
}
