using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Tcms.Http.Telemetry;
using Tcms.Server.Verbs;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server.Seeding;

/// <summary>
/// <c>seed-demo-data</c> (the Java <c>SeedDemoDataCommand</c>): parsing and reporting. The seeding is <see cref="DemoDataSeeder"/>.
/// </summary>
/// <remarks>
/// <para>Exit codes: <c>0</c> everything asked for exists; <c>1</c> the run failed, and what had committed stands; <c>2</c> a usage
/// or configuration error, nothing written; <c>3</c> the run completed and at least one fixture element was refused.</para>
/// <para>There is no <c>--reset</c>: the verb ships in the production image.</para>
/// </remarks>
public sealed partial class SeedDemoDataCommand(DemoDataSeeder seeder, ILogger<SeedDemoDataCommand> logger)
{
    public const string Name = "seed-demo-data";

    public const int OkExitCode = 0;

    public const int FailedExitCode = 1;

    public const int UsageExitCode = 2;

    public const int IncompleteExitCode = 3;

    private const string Usage = """
        Usage:
          seed-demo-data [--force]

        Fills this instance with two demo companies and everything under them — people at
        every role, projects, suites, cases with steps, plans, runs, executions with per-step
        results, evidence, defects, documentation, reports, board items and notifications —
        so that every screen can be looked at against real data.

        Everything is created through the same services the API calls, so display keys,
        versions, content hashes and rollups are the real ones.

        SAFE TO RE-RUN. A company that exists is topped up rather than recreated, and a
        project that already holds cases is left alone. --force adds a second helping of
        content to a project that already has some; use it while extending the fixture.

        There is no --reset. This ships in the production image. To start clean locally,
        drop the volumes: docker compose down -v

        """;

    /// <summary>Composes the modules the seed writes through, without the web host, and runs the verb.</summary>
    /// <remarks>
    /// Everything, provisioning included, writes on <c>ConnectionStrings:App</c>, as the Java seed did: it is the string the
    /// running container holds. The host is never started, and disposing it flushes telemetry. A usage error is answered before
    /// it is built.
    /// </remarks>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(output);
        var parsed = SeedDemoDataArguments.Parse(arguments);
        if (parsed.Unrecognised.Count > 0)
        {
            await output.WriteLineAsync($"Unrecognised option(s): {string.Join(", ", parsed.Unrecognised)}");
            await output.WriteLineAsync();
            await output.WriteLineAsync(Usage);
            return UsageExitCode;
        }

        string[] configuration = [.. arguments.Where(argument => !SeedDemoDataArguments.IsOwn(argument))];
        var builder = VerbHost.CreateBuilder(configuration);
        if (await VerbHost.AppConnectionAsync(builder, error) is not { } app)
        {
            return VerbHost.ConfigurationExitCode;
        }

        Compose(builder, app);
        using var host = builder.Build();
        host.Services.GetService<TracerProvider>();
        host.Services.GetService<MeterProvider>();
        return await host.Services.GetRequiredService<SeedDemoDataCommand>()
            .SeedAsync(parsed.Force, output, cancellationToken);
    }

    private static void Compose(HostApplicationBuilder builder, string app)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        builder.Services.Configure<ConsoleLoggerOptions>(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = app }));
        builder.Services.AddSeeding(builder.Configuration);
    }

    public async Task<int> SeedAsync(bool force, TextWriter output, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(output);
        using var activity = OperatorTelemetry.Source.StartActivity(OperatorTelemetry.SeedDemoDataSpan);
        var exitCode = await AnswerAsync(force, output, activity, cancellationToken);
        activity?.SetTag(OperatorTelemetry.ExitCode, exitCode);
        return exitCode;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The verb's outermost boundary: any failure is logged with its cause and answered as exit 1, the code a deployment script reads. Cancellation is rethrown first.")]
    private async Task<int> AnswerAsync(bool force, TextWriter output, Activity? activity, CancellationToken cancellationToken)
    {
        try
        {
            var report = await seeder.SeedAsync(force, cancellationToken);
            await output.WriteLineAsync(report.Render());
            return report.IsComplete ? OkExitCode : IncompleteExitCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            LogFailed(failure);
            return FailedExitCode;
        }
    }

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Seeding failed. Whatever had already committed stands; re-running tops up the rest rather than duplicating it")]
    private partial void LogFailed(Exception failure);
}
