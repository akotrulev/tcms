using Microsoft.Extensions.Options;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server;

/// <summary>
/// What every operator verb starts from: its own configuration, read as the web host would — <c>appsettings*.json</c>, the
/// environment, then the verb's arguments (<c>--ConnectionStrings:Owner=…</c>) — because verbs run before the web host is
/// built, and the connection string the verb writes through; the owner's is one only a verb requires (plan 025 D24).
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
    public static Task<string?> OwnerConnectionAsync(HostApplicationBuilder builder, TextWriter error) =>
        ConnectionAsync(builder, error, ConnectionStringValidator.Owner, strings => strings.Owner);

    /// <summary><c>ConnectionStrings:App</c>, or null once the reason it cannot be used is on <paramref name="error"/>.</summary>
    public static Task<string?> AppConnectionAsync(HostApplicationBuilder builder, TextWriter error) =>
        ConnectionAsync(builder, error, ConnectionStringValidator.App, strings => strings.App);

    private static async Task<string?> ConnectionAsync(
        HostApplicationBuilder builder, TextWriter error, ConnectionStringValidator validator, Func<TcmsConnectionStrings, string> read)
    {
        var connectionStrings = builder.Configuration.GetSection(TcmsConnectionStrings.SectionName).Get<TcmsConnectionStrings>()
            ?? new TcmsConnectionStrings();
        var validation = validator.Validate(Options.DefaultName, connectionStrings);
        if (validation.Failed)
        {
            await error.WriteLineAsync(validation.FailureMessage);
            return null;
        }

        return read(connectionStrings);
    }
}
