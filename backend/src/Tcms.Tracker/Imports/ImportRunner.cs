using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;
using Tcms.Tenancy.Jobs;
using Tcms.Tenancy.Persistence;

namespace Tcms.Tracker.Imports;

/// <summary>
/// Runs accepted imports — the Java <c>@Async</c> half of <c>ImportWriter</c>. Each dispatch is a task of its own, in the
/// company it names; a failure is a <c>FAILED</c> row with a sentence, recorded in a fresh scope so that what rolled back
/// cannot take the explanation with it. Shutdown cancels the runs, and what they leave <c>RUNNING</c> is the reaper's.
/// </summary>
internal sealed partial class ImportRunner(
    Channel<ImportDispatch> dispatches, CompanyJobScope jobs, TimeProvider time, ILogger<ImportRunner> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var running = new List<Task>();
        try
        {
            await foreach (var dispatch in dispatches.Reader.ReadAllAsync(stoppingToken))
            {
                running.RemoveAll(run => run.IsCompleted);
                running.Add(RunAsync(dispatch, stoppingToken));
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            LogStopped(running.Count(run => !run.IsCompleted));
        }

        await Task.WhenAll(running);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Nobody awaits a run for its result: every failure becomes its row's FAILED, and one run's cannot stop the next. Shutdown is caught first.")]
    private async Task RunAsync(ImportDispatch dispatch, CancellationToken stoppingToken)
    {
        var provider = TrackerTelemetry.ProviderName(dispatch.Confirmed.Connection.Provider);
        using var activity = TrackerTelemetry.Source.StartActivity(
            TrackerTelemetry.ImportRunSpan, ActivityKind.Internal, dispatch.Trace);
        activity?.SetTag(TelemetryAttributes.CompanyId, dispatch.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, dispatch.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, dispatch.ActorId);
        activity?.SetTag(TrackerTelemetry.ProviderTag, provider);
        try
        {
            var result = ImportResult.Failed(ImportResult.Unexplained);
            try
            {
                await jobs.RunInCompanyAsync(
                    dispatch.CompanyId,
                    async (services, token) => result = await services.GetRequiredService<ImportWriter>().RunAsync(dispatch, token),
                    stoppingToken);
            }
            catch (Exception failure) when (!stoppingToken.IsCancellationRequested)
            {
                LogCrashed(failure, dispatch.RunId);
                activity.Failed(failure);
            }

            if (result.FailureReason is { } reason)
            {
                activity?.SetTag(TelemetryAttributes.Outcome, TrackerTelemetry.FailedOutcome);
                activity?.SetStatus(ActivityStatusCode.Error);
                await FailAsync(dispatch, provider, reason, stoppingToken);
                return;
            }

            activity?.SetTag(TelemetryAttributes.Outcome, TrackerTelemetry.CompletedOutcome);
            TrackerTelemetry.RunEnded(provider, TrackerTelemetry.CompletedOutcome);
            TrackerTelemetry.ImportIssuesWritten.Add(result.IssuesWritten);
            LogCompleted(dispatch.RunId, result.IssuesWritten);
        }
        catch (Exception interrupted) when (stoppingToken.IsCancellationRequested)
        {
            LogInterrupted(interrupted, dispatch.RunId);
        }
    }

    /// <summary>The reason is not logged: it can name the source's host or one of its statuses.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The database is what failed; the reaper moves the row. Shutdown is rethrown first.")]
    private async Task FailAsync(ImportDispatch dispatch, string provider, string reason, CancellationToken stoppingToken)
    {
        LogFailed(dispatch.RunId);
        try
        {
            var recorded = false;
            await jobs.RunInCompanyAsync(
                dispatch.CompanyId,
                async (services, token) => recorded = await services.GetRequiredService<TcmsDbContext>()
                    .FailRunAsync(dispatch.RunId, reason, time.GetUtcNow(), token),
                stoppingToken);
            if (recorded)
            {
                TrackerTelemetry.RunEnded(provider, TrackerTelemetry.FailedOutcome);
            }
        }
        catch (Exception unrecordable) when (!stoppingToken.IsCancellationRequested)
        {
            LogUnrecordable(unrecordable, dispatch.RunId);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Import run {RunId} completed: {Issues} issues written")]
    private partial void LogCompleted(Guid runId, int issues);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Import run {RunId} failed; the reason is on its report")]
    private partial void LogFailed(Guid runId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import run {RunId} failed unexpectedly")]
    private partial void LogCrashed(Exception failure, Guid runId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Import run {RunId} could not be marked failed; the reaper will")]
    private partial void LogUnrecordable(Exception failure, Guid runId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Import run {RunId} was interrupted by shutdown")]
    private partial void LogInterrupted(Exception cause, Guid runId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Import runner stopping with {Runs} runs unfinished")]
    private partial void LogStopped(int runs);
}
