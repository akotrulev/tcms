using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ArtifactRow = Tcms.Reporting.Persistence.ReportArtifact;
using JobRow = Tcms.Reporting.Persistence.ReportJob;

namespace Tcms.Reporting;

/// <summary>
/// The worker's half — the Java <c>ReportJobRunner</c>: per job, a claim, a computation over freshly projected facts, the
/// bytes, and the completion, each committed on its own.
/// </summary>
/// <remarks>
/// The claim commits alone so that a job which kills the process is left visibly <c>RUNNING</c> and is reaped, never retried
/// for ever. The bytes are written before the rows: an orphan file is findable by the job id in its key, while a completed
/// job whose download is a 404 cannot be repaired.
/// </remarks>
internal sealed partial class ReportJobRunner(
    TcmsDbContext db,
    ICompanyContext companyContext,
    IExecutionFactRefresh facts,
    ReportComputations computations,
    ReportHeaders headers,
    ReportRenderers renderers,
    IReportStore store,
    IOptions<ReportingOptions> options,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<ReportJobRunner> logger) : IReportJobRunner
{
    // So a company queueing faster than the worker renders cannot starve every company after it.
    private const int MaxJobsPerTick = 25;

    private const string Unexplained = "The report could not be generated. The server log has the details.";

    private const string Abandoned =
        "This report stopped before it finished — the server was interrupted while producing it. Nothing was saved; generate it again.";

    private sealed record Computed(JobRow Job, DateTimeOffset Watermark, ReportDocument Document);

    private sealed record Stored(ReportFormat Format, string Key, string ModelKey);

    public async Task<int> RunPendingJobsAsync(CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();

        // Reaped jobs are not counted against the tick's budget: failing a row is not generating a report.
        var reaped = await FailStuckJobsAsync(cancellationToken);
        var run = 0;
        while (run < MaxJobsPerTick && await db.ClaimOldestJobAsync(time.GetUtcNow(), cancellationToken) is { } jobId)
        {
            await GenerateAsync(companyId, jobId, cancellationToken);
            ForgetJob();
            run++;
        }

        return run + reaped;
    }

    // Nothing one job tracked, saved or not, is carried into the next.
    private void ForgetJob() => db.ChangeTracker.Clear();

    /// <summary>
    /// Fails the claims older than the configured timeout: the process that held them is gone. It cannot reach a job of this
    /// worker's own, which is never claimed while this runs.
    /// </summary>
    private async Task<int> FailStuckJobsAsync(CancellationToken cancellationToken)
    {
        var cutoff = (time.GetUtcNow() - options.Value.StuckJobTimeout).UtcDateTime;
        var stranded = await db.Set<JobRow>().AsNoTracking()
            .Where(job => job.Status == JobRow.Running && job.StartedAt < cutoff)
            .Select(job => job.Id)
            .ToListAsync(cancellationToken);
        foreach (var jobId in stranded)
        {
            LogAbandoned(jobId, cutoff);
            await FailAsync(jobId, Abandoned, "abandoned", cancellationToken);
        }

        return stranded.Count;
    }

    /// <summary>Everything after the claim. A job that fails is a <c>FAILED</c> row, never a failed tick.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One report's failure is recorded on its row and must not cost the jobs behind it. Shutdown is rethrown first.")]
    private async Task GenerateAsync(Guid companyId, Guid jobId, CancellationToken cancellationToken)
    {
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.JobRunSpan);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        try
        {
            var computed = await ComputeAsync(jobId, span, cancellationToken);
            var stored = await StoreAsync(computed, cancellationToken);
            await CompleteAsync(computed, stored, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ArgumentException refusal) when (ReportRefusal.IsRefusal(refusal))
        {
            // The sentence may quote a parameter value, which goes to the job's row and never to the log.
            LogRefused(jobId);
            await FailAsync(jobId, refusal.Message, "failed", cancellationToken);
        }
        catch (Exception failure)
        {
            span.Failed(failure);
            LogFailed(failure, jobId);
            await FailAsync(jobId, Unexplained, "failed", cancellationToken);
        }
    }

    /// <summary>Refresh, then compute, in one transaction, so the watermark is exact and not "since the last tick".</summary>
    private async Task<Computed> ComputeAsync(Guid jobId, Activity? span, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var job = await db.Set<JobRow>().AsNoTracking().SingleAsync(row => row.Id == jobId, cancellationToken);
        span?.SetTag(TelemetryAttributes.ProjectId, job.ProjectId);

        await facts.RefreshAsync(cancellationToken);
        var watermark = time.GetUtcNow();
        var parameters = ReportParameters.Parse(job.Parameters);
        var model = await computations.Require(job.Type).ComputeAsync(job.ProjectId, parameters, cancellationToken);
        // After the computation, so that refused parameters fail the job on their own sentence.
        var header = await headers.OfAsync(job, parameters, time.GetUtcNow(), watermark, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new Computed(job, watermark, new ReportDocument(header, model));
    }

    /// <summary>
    /// Outside any transaction: rendering is CPU and the store is a disk. The JSON model is written beside every format, so
    /// the screen and the export are one computation; asked for by name, it is the one artifact.
    /// </summary>
    private async Task<Stored> StoreAsync(Computed computed, CancellationToken cancellationToken)
    {
        var format = Enum.Parse<ReportFormat>(computed.Job.Format);
        var key = await PutAsync(computed, format, cancellationToken);
        return new Stored(
            format,
            key,
            format == ReportFormat.JSON ? key : await PutAsync(computed, ReportFormat.JSON, cancellationToken));
    }

    // Company first, so a company's files are one subtree; nothing a client sent is part of the key.
    private async Task<string> PutAsync(Computed computed, ReportFormat format, CancellationToken cancellationToken)
    {
        var extension = renderers.Require(format).FileExtension;
        var key = $"{computed.Job.CompanyId}/{computed.Job.Id}/{ids.NewId()}.{extension}";
        var bytes = renderers.Render(format, computed.Document);
        await store.PutAsync(key, bytes, cancellationToken);
        ReportingTelemetry.ArtifactSize.Record(
            bytes.LongLength, new KeyValuePair<string, object?>(ReportingTelemetry.FormatTag, extension));
        return key;
    }

    private async Task CompleteAsync(Computed computed, Stored stored, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = time.GetUtcNow();
        var artifact = ArtifactRow.Of(ids.NewId(), computed.Job, stored.Format, stored.Key, computed.Watermark, now);
        db.Add(artifact);
        var model = artifact;
        if (stored.ModelKey != stored.Key)
        {
            model = ArtifactRow.Of(ids.NewId(), computed.Job, ReportFormat.JSON, stored.ModelKey, computed.Watermark, now);
            db.Add(model);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (await db.CompleteJobAsync(computed.Job.Id, artifact.Id, model.Id, now, cancellationToken) == 0)
        {
            LogSuperseded(computed.Job.Id);
            return;
        }

        await transaction.CommitAsync(cancellationToken);
        Count("completed");
        LogCompleted(computed.Job.Id, computed.Job.Type, computed.Job.Format);
    }

    /// <summary>A transaction of its own, so that whatever rolled back does not take the explanation with it.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The database itself failed: rethrowing would abandon every job behind this one for a fault the next tick meets again.")]
    private async Task FailAsync(Guid jobId, string reason, string outcome, CancellationToken cancellationToken)
    {
        try
        {
            if (await db.FailJobAsync(jobId, reason, time.GetUtcNow(), cancellationToken) > 0)
            {
                Count(outcome);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception unrecordable)
        {
            LogUnrecorded(unrecordable, jobId);
        }
    }

    private static void Count(string outcome) =>
        ReportingTelemetry.Jobs.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));

    [LoggerMessage(Level = LogLevel.Information, Message = "Report job {JobId} completed: {ReportType} as {Format}")]
    private partial void LogCompleted(Guid jobId, string reportType, string format);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report job {JobId} failed: its parameters describe nothing that can be computed")]
    private partial void LogRefused(Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report job {JobId} failed")]
    private partial void LogFailed(Exception failure, Guid jobId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report job {JobId} was claimed before {Cutoff} and is still RUNNING; failing it")]
    private partial void LogAbandoned(Guid jobId, DateTime cutoff);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report job {JobId} was no longer RUNNING when its report was ready; nothing recorded")]
    private partial void LogSuperseded(Guid jobId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Report job {JobId} could not be marked failed")]
    private partial void LogUnrecorded(Exception failure, Guid jobId);
}
