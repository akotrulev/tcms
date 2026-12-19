using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Staffing.UnitTests;

/// <summary>
/// <see cref="StaffingServiceCollectionExtensions.AddTcmsStaffing"/> as the host wires it, beside <c>AddTcmsTenancy()</c>, the
/// <c>AddTcmsHttp()</c> seams it expects and <c>Tcms.Identity</c>'s two ports, over a connection string nothing opens.
/// </summary>
internal static class StaffingServices
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddSingleton(Substitute.For<IProjectAccess>());
        services.AddSingleton(Substitute.For<IPeopleDirectory>());
        services.AddTcmsTenancy();
        services.AddTcmsStaffing();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
