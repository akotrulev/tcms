using Microsoft.Extensions.Configuration;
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

namespace Tcms.Assist.UnitTests;

/// <summary><c>AddTcmsAssist()</c> as the host wires it, beside <c>AddTcmsTenancy()</c>, over a connection string nothing opens.</summary>
internal static class AssistServices
{
    public static ServiceProvider Build(IReadOnlyDictionary<string, string?>? settings = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = "Host=never.invalid;Database=tcms;Username=tcms_app" }));
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings ?? new Dictionary<string, string?>()).Build());
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IIdGenerator>(new UuidV7IdGenerator(TimeProvider.System));
        services.AddTcmsTenancy();
        services.AddScoped(_ => Substitute.For<IProjectAccess>());
        services.AddScoped(_ => Substitute.For<IAiTokens>());
        services.AddScoped(_ => Substitute.For<IPeopleDirectory>());
        services.AddSingleton(Substitute.For<IAssistantCredentials>());
        services.AddTcmsAssist();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
