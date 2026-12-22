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

namespace Tcms.Tracker.UnitTests;

/// <summary>
/// <see cref="TrackerServiceCollectionExtensions.AddTcmsTracker"/> as the host wires it: beside <c>AddTcmsTenancy()</c>, the
/// <c>AddTcmsHttp()</c> seams and the Project and Identity ports it expects, over a connection string nothing opens.
/// </summary>
internal static class TrackerServices
{
    /// <param name="configure">Registrations made after the module's, so they win: a test's stub handler for a named client.</param>
    public static ServiceProvider Build(Action<IServiceCollection>? configure = null)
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
        services.AddScoped(_ => Substitute.For<IProjectKeys>());
        services.AddScoped(_ => Substitute.For<IProjectClassification>());
        services.AddScoped(_ => Substitute.For<IReleaseAreaLimits>());
        services.AddScoped(_ => Substitute.For<IClassificationValueWriteService>());
        services.AddScoped(_ => Substitute.For<IProjectRepositories>());
        services.AddScoped(_ => Substitute.For<ICompanyMembershipRepository>());
        services.AddSingleton(Substitute.For<IAttachmentStore>());
        services.AddTcmsTracker();
        configure?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
