using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.Crm;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Provisioning;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server;

/// <summary>
/// <c>Tcms.Server &lt;verb&gt;</c> for the verbs of <see cref="OperatorCommands"/>: the modules they use, composed without
/// the web host and without <c>Tcms.Auth</c>, so no verb needs a session signing key.
/// </summary>
/// <remarks>
/// <para>The host is built and never started: starting it would run the outbox dispatcher beside the command and validate
/// settings only the web host needs. The OpenTelemetry providers, which a started host would create, are resolved here,
/// and disposing the host flushes them.</para>
/// <para>Logs go to <c>stderr</c>, and EF Core's statements are left out: <c>stdout</c> is what the operator asked for.</para>
/// </remarks>
public sealed class ProvisioningVerb(string name, TextWriter output, TextWriter error)
{
    public async Task<int> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var builder = VerbHost.CreateBuilder(arguments);
        if (await VerbHost.OwnerConnectionAsync(builder, error) is not { } owner)
        {
            return VerbHost.ConfigurationExitCode;
        }

        Compose(builder, owner);
        using var host = builder.Build();
        host.Services.GetService<TracerProvider>();
        host.Services.GetService<MeterProvider>();
        return await host.Services.GetRequiredService<OperatorCommandRunner>().RunAsync(name, arguments, output, cancellationToken);
    }

    /// <summary>The modules' one pool is the owner's here: row-level security is forced on the owner too.</summary>
    private static void Compose(HostApplicationBuilder builder, string owner)
    {
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        builder.Services.Configure<ConsoleLoggerOptions>(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddTcmsHttp();
        builder.Services.AddTcmsTelemetry(builder.Configuration);
        builder.Services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = owner }));
        builder.Services.AddTcmsTenancy();
        builder.Services.AddTcmsStorage();
        builder.Services.AddTcmsProject();
        builder.Services.AddTcmsIdentity();
        builder.Services.AddTcmsCrm();
        builder.Services.AddTcmsProvisioning();
    }
}
