using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server;

/// <summary>
/// What every operator verb starts from: its own configuration, read as the web host would — <c>appsettings*.json</c>, the
/// environment, then the verb's arguments (<c>--ConnectionStrings:Owner=…</c>) — because verbs run before the web host is
/// built, and the owner's connection string, which only verbs require (plan 025 D24).
/// </summary>
internal static class VerbHost
{
    /// <summary>The configuration is missing or malformed; nothing was run.</summary>
    public const int ConfigurationExitCode = 2;

    public static HostApplicationBuilder CreateBuilder(IReadOnlyList<string> arguments) =>
        Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = [.. arguments],
            ContentRootPath = AppContext.BaseDirectory,
        });

    /// <summary><c>ConnectionStrings:Owner</c>, or null once the reason it cannot be used is on <paramref name="error"/>.</summary>
    public static async Task<string?> OwnerConnectionAsync(HostApplicationBuilder builder, TextWriter error)
    {
        var connectionStrings = builder.Configuration.GetSection(TcmsConnectionStrings.SectionName).Get<TcmsConnectionStrings>()
            ?? new TcmsConnectionStrings();
        var validation = ConnectionStringValidator.Owner.Validate(Options.DefaultName, connectionStrings);
        if (validation.Failed)
        {
            await error.WriteLineAsync(validation.FailureMessage);
            return null;
        }

        return connectionStrings.Owner;
    }
}
