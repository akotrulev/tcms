using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Tcms.Http;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Billing.UnitTests;

/// <summary>
/// <see cref="BillingServiceCollectionExtensions.AddTcmsBilling"/> as the host wires it, beside <c>AddTcmsTenancy()</c>, and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens. What <c>Tcms.Identity</c> and <c>Tcms.Crm</c>
/// answer in the host is substituted here.
/// </summary>
internal static class BillingServices
{
    public static ServiceProvider Build()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddSingleton(Substitute.For<IProjectAccess>());
        services.AddSingleton(Substitute.For<IPeopleDirectory>());
        services.AddSingleton(Substitute.For<IClientDirectory>());
        services.AddSingleton(Substitute.For<IRoleAssignmentRepository>());
        services.AddTcmsBilling();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
