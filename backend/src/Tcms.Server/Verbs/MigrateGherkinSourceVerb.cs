using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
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
using Tcms.Repository;
using Tcms.Repository.Features;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Server.Verbs;

/// <summary>
/// <c>migrate-gherkin-source</c> (the Java <c>MigrateGherkinSourceCommand</c>): parsing, resolving <c>--slug</c> and
/// <c>--actor</c>, and reporting. The migration itself is <c>GherkinBackfill</c>.
/// </summary>
/// <remarks>
/// <para>Unlike the provisioning verbs it connects as <c>tcms_app</c>: it writes case content, which row-level security
/// polices as it does the web host's writes.</para>
/// <para>Exit codes: <c>0</c> nothing is left on the blob; <c>1</c> no company has the slug, or the run failed (what had
/// committed stands); <c>2</c> a usage or configuration error, or an actor who cannot author; <c>3</c> the run finished and
/// some cases are still on the blob.</para>
/// </remarks>
public sealed partial class MigrateGherkinSourceVerb(ChildScopes scopes, ILogger<MigrateGherkinSourceVerb> logger)
    : IGherkinSourceMigration
{
    public const string Name = "migrate-gherkin-source";

    public const int OkExitCode = 0;

    public const int FailedExitCode = 1;

    public const int UsageExitCode = 2;

    public const int IncompleteExitCode = 3;

    private const string Usage = """
        Usage:
          migrate-gherkin-source --slug=<slug> --actor=<email> [--dry-run]

        Gives every Gherkin case in one company the step rows it should have had. Cases
        authored before the unified step model kept their whole scenario in one text column
        and have no steps, so executing one records a single verdict instead of a verdict per
        step. This parses that text into rows and writes a new case version authored by
        --actor.

        --actor must be an ACTIVE member of --slug's company, and must be able to SEE every
        project being migrated: the version snapshot records the case's classification, and a
        snapshot rendered by somebody without the grant would record it as unclassified. A
        Company Admin satisfies both. Cases in a project the actor cannot see are listed and
        left alone.

        gherkin_source is NOT cleared. It is the proof the migration was faithful; a later
        release drops the column once every instance reports nothing left on it.

        SAFE TO RE-RUN. A case that already has steps is listed as such and untouched.
        --dry-run reports exactly what a real run would do and writes nothing.

        Exit 3 means the run finished and some cases are still on the blob — they did not
        parse, or they hold a Scenario Outline or several scenarios. Each is listed with the
        line to look at. Exit 2 means nothing ran.

        """;

    /// <summary>Composes the modules the backfill writes through, without the web host, and runs the verb.</summary>
    /// <remarks>The host is built and never started, as for the provisioning verbs; disposing it flushes telemetry.</remarks>
    public static async Task<int> RunAsync(
        IReadOnlyList<string> arguments, TextWriter output, TextWriter error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var builder = VerbHost.CreateBuilder([.. arguments.Where(argument => !MigrateGherkinSourceArguments.IsOwn(argument))]);
        if (await VerbHost.AppConnectionAsync(builder, error) is not { } app)
        {
            return VerbHost.ConfigurationExitCode;
        }

        Compose(builder, app);
        using var host = builder.Build();
        host.Services.GetService<TracerProvider>();
        host.Services.GetService<MeterProvider>();
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MigrateGherkinSourceVerb>()
            .TracedAsync(arguments, output, cancellationToken);
    }

    /// <summary>Resolves the actor, then the company, then the membership. It writes nothing, whichever way it answers.</summary>
    public async Task<GherkinSourceResolution> ResolveAsync(string slug, string actorEmail, CancellationToken cancellationToken)
    {
        var actor = await scopes.InInstanceAsync(
            services => services.GetRequiredService<IAppUserRepository>().FindByEmailAsync(actorEmail, cancellationToken));
        if (actor is null)
        {
            return new GherkinSourceResolution.NoSuchActor(
                $"No account on this instance has the address '{actorEmail}', so there is nobody to author the migration of "
                + $"'{slug}'.");
        }

        var company = await scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>().Set<Company>()
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Slug == slug, cancellationToken));
        if (company is null)
        {
            return new GherkinSourceResolution.NoSuchCompany(
                $"No company on this instance has the slug '{slug}', so '{actorEmail}' has nothing to migrate.");
        }

        var isMember = await scopes.InCompanyAsync(company.Id, services => services
            .GetRequiredService<ICompanyMembershipRepository>()
            .IsActiveMemberAsync(company.Id, actor.Id, cancellationToken));
        return isMember
            ? new GherkinSourceResolution.Ready(company.Id, actor.Id)
            : new GherkinSourceResolution.NotAMember(
                $"'{actorEmail}' is not an active member of '{slug}', so it cannot author that company's case versions. "
                + "Nothing was migrated.");
    }

    /// <summary>One line per case, then the totals, and the exit code. Every count is printed, zero included.</summary>
    public static (int ExitCode, IReadOnlyList<string> Lines) Report(string slug, GherkinBackfillReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var verb = report.DryRun ? "would-migrate" : "migrated";
        var heading = $"migrate-gherkin-source — company '{slug}'" + (report.DryRun ? " (dry run — nothing was written)" : "");
        List<string> lines =
        [
            heading,
            "",
            .. report.Entries.Select(entry => Line(entry, verb)),
            "",
            $"  {report.Entries.Count} case(s) found on gherkin_source: "
                + $"{report.CountOf(GherkinBackfillReport.Outcome.Migrated)} {verb}, "
                + $"{report.CountOf(GherkinBackfillReport.Outcome.AlreadyMigrated)} already had steps, "
                + $"{report.StillOnTheBlob} still on the blob.",
        ];
        if (report.StillOnTheBlob == 0)
        {
            return (OkExitCode, lines);
        }

        lines.Add("");
        lines.Add($"INCOMPLETE — {report.StillOnTheBlob} case(s) still hold their procedure only in gherkin_source. "
            + "Their text is unchanged and the app still shows it; fix each one above and run this again.");
        return (IncompleteExitCode, lines);
    }

    private static string Line(GherkinBackfillReport.Entry entry, string verb) =>
        entry.Result == GherkinBackfillReport.Outcome.Migrated
            ? $"  {entry.CaseKey} {verb} ({entry.Steps} steps)" + (entry.Note is null ? "" : $"; {entry.Note}")
            : $"  {entry.CaseKey} skipped: {entry.Reason}";

    private static void Compose(HostApplicationBuilder builder, string app)
    {
        builder.Logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
        builder.Services.Configure<ConsoleLoggerOptions>(console => console.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Services.AddTcmsHttp();
        builder.Services.AddTcmsTelemetry(builder.Configuration);
        builder.Services.AddSingleton(Options.Create(new TcmsConnectionStrings { App = app }));
        builder.Services.AddTcmsTenancy();
        builder.Services.AddTcmsStorage();
        builder.Services.AddTcmsProject();
        builder.Services.AddTcmsIdentity();
        builder.Services.AddTcmsRepository(builder.Configuration);
        builder.Services.AddTcmsCrm();
        builder.Services.AddScoped<MigrateGherkinSourceVerb>();
    }

    private async Task<int> TracedAsync(IReadOnlyList<string> arguments, TextWriter output, CancellationToken cancellationToken)
    {
        using var activity = OperatorTelemetry.Source.StartActivity(OperatorTelemetry.MigrateGherkinSourceSpan);
        var exitCode = await AnswerAsync(arguments, output, activity, cancellationToken);
        activity?.SetTag(OperatorTelemetry.ExitCode, exitCode);
        return exitCode;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The verb's outermost boundary: any failure is logged with its cause and answered as exit 1, the code a deployment script reads. Cancellation is rethrown first.")]
    private async Task<int> AnswerAsync(
        IReadOnlyList<string> arguments, TextWriter output, Activity? activity, CancellationToken cancellationToken)
    {
        string? slug = null;
        try
        {
            var parsed = MigrateGherkinSourceArguments.Parse(arguments);
            slug = parsed.Slug;
            return await MigrateAsync(parsed, output, activity, cancellationToken);
        }
        catch (OperatorUsageException usage)
        {
            await output.WriteLineAsync(usage.Message);
            await output.WriteLineAsync();
            await output.WriteLineAsync(Usage);
            return UsageExitCode;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            LogFailed(failure, slug);
            return FailedExitCode;
        }
    }

    private async Task<int> MigrateAsync(
        MigrateGherkinSourceArguments parsed, TextWriter output, Activity? activity, CancellationToken cancellationToken)
    {
        var resolution = await ResolveAsync(parsed.Slug, parsed.Actor, cancellationToken);
        if (resolution is not GherkinSourceResolution.Ready ready)
        {
            await output.WriteLineAsync(resolution.Message);
            return resolution.ExitCode;
        }

        activity?.SetTag(TelemetryAttributes.CompanyId, ready.CompanyId);
        activity?.SetTag(TelemetryAttributes.UserId, ready.ActorUserId);
        var report = await scopes.InCompanyAsync(ready.CompanyId, services => services
            .GetRequiredService<IGherkinBackfill>()
            .RunAsync(ready.ActorUserId, parsed.DryRun, cancellationToken));
        var (exitCode, lines) = Report(parsed.Slug, report);
        foreach (var line in lines)
        {
            await output.WriteLineAsync(line);
        }

        LogFinished(ready.CompanyId, report.CountOf(GherkinBackfillReport.Outcome.Migrated), report.StillOnTheBlob, report.DryRun);
        return exitCode;
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Gherkin backfill of company {CompanyId} finished: {Migrated} migrated, {StillOnTheBlob} still on the blob, dry run {DryRun}")]
    private partial void LogFinished(Guid companyId, int migrated, int stillOnTheBlob, bool dryRun);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Migrating '{Slug}' failed. Whatever had already committed stands, and re-running after fixing the cause skips it")]
    private partial void LogFailed(Exception failure, string? slug);
}
