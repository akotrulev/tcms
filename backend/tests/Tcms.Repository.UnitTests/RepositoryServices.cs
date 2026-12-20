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

namespace Tcms.Repository.UnitTests;

/// <summary>
/// <see cref="RepositoryServiceCollectionExtensions.AddTcmsRepository"/> as the host wires it: beside <c>AddTcmsTenancy()</c>, <c>AddTcmsProject()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. The ports <c>Tcms.Identity</c> implements and the attachment store (which <c>Tcms.Storage</c> builds over a directory) are substitutes, as in
/// <c>Tcms.Project.UnitTests</c>.
/// </summary>
internal static class RepositoryServices
{
    public static ServiceProvider Build(IConfiguration? configuration = null)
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
        services.AddSingleton(Substitute.For<IAttachmentStore>());
        services.AddScoped(_ => Substitute.For<IProjectAccess>());
        services.AddScoped(_ => Substitute.For<IPeopleDirectory>());
        services.AddScoped(_ => Substitute.For<ITeamDirectory>());
        services.AddScoped(_ => Substitute.For<IClientDirectory>());
        services.AddScoped(_ => Substitute.For<IProjectManagers>());
        services.AddScoped(_ => Substitute.For<IProjectMemberDirectory>());
        services.AddTcmsProject();
        services.AddTcmsRepository(configuration);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
