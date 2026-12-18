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

namespace Tcms.Execution.UnitTests;

/// <summary>
/// <see cref="ExecutionServiceCollectionExtensions.AddTcmsExecution"/> as the host wires it: beside <c>AddTcmsTenancy()</c> and the
/// <c>AddTcmsHttp()</c> seams it expects, over a connection string nothing opens.
/// </summary>
internal static class ExecutionServices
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
        services.AddScoped(_ => Substitute.For<IReviewLadder>());
        services.AddScoped(_ => Substitute.For<IPeopleDirectory>());
        services.AddScoped(_ => Substitute.For<ICompanyMembershipRepository>());
        services.AddScoped(_ => Substitute.For<ITrackerBindingDirectory>());
        services.AddSingleton(Substitute.For<IAttachmentStore>());
        services.AddSingleton(Substitute.For<IRawReportStore>());
        services.AddTcmsExecution();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
