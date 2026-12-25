using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Work.UnitTests;

/// <summary>
/// <see cref="WorkServiceCollectionExtensions.AddTcmsWork"/> as the host wires it: beside <c>AddTcmsTenancy()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. The four ports <c>Tcms.Project</c>,
/// <c>Tcms.Identity</c> and <c>Tcms.Tracker</c> answer in the host are substitutes.
/// </summary>
internal static class WorkServices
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
        services.AddTcmsWork();
        services.AddSingleton(Substitute.For<IProjectAccess>());
        services.AddSingleton(Substitute.For<IPeopleDirectory>());
        services.AddSingleton(Substitute.For<ITeamDirectory>());
        services.AddSingleton(Substitute.For<IReleaseProofs>());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
