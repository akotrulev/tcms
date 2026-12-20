using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DefinitionRow = Tcms.Reporting.Persistence.ReportDefinition;
using JobRow = Tcms.Reporting.Persistence.ReportJob;

namespace Tcms.Reporting;

/// <summary>
/// The request half of the pipeline — the Java <c>ReportJobService</c>: gate, refuse what can be refused now, write one
/// <c>PENDING</c> row. The worker does the rest. Generating is exporting, so it costs <c>project:contribute</c>.
/// </summary>
internal sealed partial class ReportJobService(
    TcmsDbContext db,
    ProjectScope scope,
    ReportTypes types,
    ReportRenderers renderers,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<ReportJobService> logger) : IReportJobService
{
    private const int MaxIdempotencyKey = 200;

    private const string IdempotencyIndex = "report_job_created_idempotency_key_idx";

    public async Task<ReportJobRequest> RequestAsync(
        Guid userId,
        Guid projectId,
        Guid? definitionId,
        string? type,
        string? format,
        string? parameters,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        using var span = ReportingTelemetry.Source.StartActivity(ReportingTelemetry.JobRequestSpan);
        span?.SetTag(TelemetryAttributes.CompanyId, companyId);
        span?.SetTag(TelemetryAttributes.ProjectId, projectId);
        span?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            switch (await scope.GateAsync(userId, projectId, ReportPermissions.Export, cancellationToken))
            {
                case ProjectScope.Gate.Unreachable:
                    return new ReportJobRequest.NotFound();
                case ProjectScope.Gate.Denied:
                    return new ReportJobRequest.Forbidden();
            }

            if (idempotencyKey is { Length: > MaxIdempotencyKey })
            {
                return Refused("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters.");
            }

            // Before anything is validated: a retry of a request that landed asks whether it did, even if its payload has drifted.
            if (idempotencyKey is not null && await ReplayAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
            {
                return replay;
            }

            var definition = definitionId is null
                ? null
                : await db.Set<DefinitionRow>().AsNoTracking().SingleOrDefaultAsync(
                    row => row.Id == definitionId && row.ProjectId == projectId && row.OwnerId == userId, cancellationToken);
            var errors = ReportJobRules.Refusals(types, renderers, definitionId, definition, type, format, parameters);
            if (errors.Count > 0)
            {
                LogRefused(projectId, string.Join(", ", errors.Keys));
                return new ReportJobRequest.Invalid(errors);
            }

            // Both are present: the rules refuse every other case. A saved report says the type and the base of the parameters.
            var wanted = ReportJobRules.ParseFormat(format)
                ?? throw new InvalidOperationException("A request with no format passed validation.");
            var computed = definition?.Type ?? type ?? throw new InvalidOperationException("A request with no type passed validation.");
            var selection = definition is null
                ? string.IsNullOrWhiteSpace(parameters) ? "{}" : parameters
                : ReportParameters.Merge(definition.Parameters, parameters ?? "{}");

            var job = JobRow.Request(
                ids.NewId(), companyId, projectId, definitionId, computed, wanted, selection, userId, idempotencyKey, time.GetUtcNow());
            return await QueueAsync(job, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure)
        {
            span.Failed(failure);
            throw;
        }
    }

    private async Task<ReportJobRequest> QueueAsync(JobRow job, CancellationToken cancellationToken)
    {
        db.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (job.CreatedIdempotencyKey is not null
                && exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: IdempotencyIndex })
        {
            // The same key, sent twice at once: the other request won, and its job is this one's answer.
            db.ChangeTracker.Clear();
            if (await ReplayAsync(job.ProjectId, job.CreatedIdempotencyKey, cancellationToken) is not { } winner)
            {
                throw;
            }

            return winner;
        }

        Count("accepted");
        LogAccepted(job.Id, job.ProjectId, job.Type, job.Format);
        return new ReportJobRequest.Accepted(ReportJobViews.Of(job));
    }

    // Whatever became of it: a retry of a request whose job failed is still that request, and the failure is on the job.
    private async Task<ReportJobRequest?> ReplayAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var job = await db.Set<JobRow>().AsNoTracking().SingleOrDefaultAsync(
            row => row.ProjectId == projectId && row.CreatedIdempotencyKey == idempotencyKey, cancellationToken);
        if (job is null)
        {
            return null;
        }

        Count("replayed");
        LogReplayed(job.Id, projectId);
        return new ReportJobRequest.Replayed(ReportJobViews.Of(job));
    }

    private static ReportJobRequest.Invalid Refused(string field, string sentence) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [sentence] });

    private static void Count(string outcome) =>
        ReportingTelemetry.Jobs.Add(1, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));

    [LoggerMessage(Level = LogLevel.Information, Message = "Report job {JobId} queued for project {ProjectId}: {ReportType} as {Format}")]
    private partial void LogAccepted(Guid jobId, Guid projectId, string reportType, string format);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Report request replayed job {JobId} of project {ProjectId}")]
    private partial void LogReplayed(Guid jobId, Guid projectId);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Report request for project {ProjectId} refused on {Fields}")]
    private partial void LogRefused(Guid projectId, string fields);
}
