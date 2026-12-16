using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

/// <summary>
/// <see cref="TenancyServiceCollectionExtensions.AddTcmsTenancy"/> as the host wires it, over a connection
/// string nothing ever opens: these tests build models and SQL text, never a connection.
/// </summary>
internal static class TenancyServices
{
    public const string NeverOpened = "Host=never.invalid;Database=tcms;Username=tcms_app";

    public static ServiceProvider Build(bool withProbeModule = true)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = NeverOpened }));
        services.AddTcmsTenancy();
        if (withProbeModule)
        {
            services.RegisterModule(typeof(ProbeRow).Assembly);
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}
