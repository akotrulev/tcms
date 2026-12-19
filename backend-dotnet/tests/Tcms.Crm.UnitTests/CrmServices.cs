using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Crm.UnitTests;

/// <summary>
/// <see cref="CrmServiceCollectionExtensions.AddTcmsCrm"/> as the host wires it, beside <c>AddTcmsTenancy()</c>, and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. The ports <c>Tcms.Identity</c> and
/// <c>Tcms.Project</c> implement are substitutes.
/// </summary>
internal static class CrmServices
{
    /// <param name="access">The caller's permissions; none are held unless the test says so.</param>
    public static ServiceProvider Build(IProjectAccess? access = null, IPeopleDirectory? people = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddScoped(_ => access ?? Substitute.For<IProjectAccess>());
        services.AddScoped(_ => people ?? Substitute.For<IPeopleDirectory>());
        services.AddScoped(_ => Substitute.For<IProjectViews>());
        services.AddTcmsCrm();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
