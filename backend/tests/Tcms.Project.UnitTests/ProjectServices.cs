using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Project.UnitTests;

/// <summary>
/// <see cref="ProjectServiceCollectionExtensions.AddTcmsProject"/> as the host wires it: beside <c>AddTcmsTenancy()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. The ports <c>Tcms.Identity</c> implements
/// (<see cref="IProjectAccess"/>, <see cref="IPeopleDirectory"/>, <see cref="ITeamDirectory"/>) and the <see cref="IClientDirectory"/>
/// <c>Tcms.Crm</c> implements are substitutes, as <c>Tcms.Project</c> sees neither module.
/// </summary>
internal static class ProjectServices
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
        services.AddScoped(_ => Substitute.For<IProjectAccess>());
        services.AddScoped(_ => Substitute.For<IPeopleDirectory>());
        services.AddScoped(_ => Substitute.For<ITeamDirectory>());
        services.AddScoped(_ => Substitute.For<IClientDirectory>());
        services.AddScoped(_ => Substitute.For<IProjectManagers>());
        services.AddTcmsProject();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
