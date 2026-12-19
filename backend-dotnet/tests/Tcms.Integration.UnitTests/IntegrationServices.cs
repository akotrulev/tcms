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

namespace Tcms.Integration.UnitTests;

/// <summary>
/// <see cref="IntegrationServiceCollectionExtensions.AddTcmsIntegration"/> as the host wires it: beside <c>AddTcmsTenancy()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens, with the
/// ports the composition root supplies from other modules substituted.
/// </summary>
internal static class IntegrationServices
{
    public static ServiceProvider Build(
        Action<IServiceCollection>? configure = null, IConfiguration? configuration = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        configuration ??= new ConfigurationBuilder().Build();
        services.AddSingleton(configuration);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddScoped(_ => Substitute.For<IProjectAccess>());
        services.AddScoped(_ => Substitute.For<IProjectMemberDirectory>());
        services.AddScoped(_ => Substitute.For<IPeopleDirectory>());
        services.AddScoped(_ => Substitute.For<ITeamDirectory>());
        services.AddTcmsIntegration(configuration);
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
