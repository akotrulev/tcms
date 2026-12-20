using System.Diagnostics;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ImportDroppedFieldRow = Tcms.Tracker.Persistence.ImportDroppedField;
using ImportRunRow = Tcms.Tracker.Persistence.ImportRun;
using ImportRunView = Tcms.Http.Contract.ImportRun;
using IssueStatusRow = Tcms.Tracker.Persistence.IssueStatus;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Tracker.Imports;

/// <summary>
/// The Java <c>ImportRunService</c>: accept a confirmed import, record it, dispatch it, and serve its report afterwards.
/// Every operation costs <c>project:contribute</c>, reads included: a report names the source site and the account connected to it.
/// </summary>
internal sealed partial class ImportRunService(
    TcmsDbContext db,
    ProjectScope scope,
    ImportSources sources,
    IOptions<ImportSettings> settings,
    Channel<ImportDispatch> dispatches,
    IPeopleDirectory people,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<ImportRunService> logger)
{
    /// <summary>The longest <c>Idempotency-Key</c> stored, the contract's <c>maxLength</c>.</summary>
    public const int MaxIdempotencyKey = 200;

    private const string Contribute = "project:contribute";
    private const string IdempotencyIndex = "uq_import_run_idempotency";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<ImportStart>> StartAsync(
        Guid userId, ImportStartBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (body.ProjectId is not { } projectId)
        {
            return new TrackerGate<ImportStart>.Allowed(
                new ImportStart.Invalid(FieldErrors.One("projectId", "Name the project to import into.")));
        }

        return await scope.GatedAsync(
            userId, projectId, Contribute,
            project => AcceptAsync(userId, project, body, idempotencyKey, cancellationToken), cancellationToken);
    }

    /// <summary>The run first: the project to gate against is a property of the stored row. No call leaves this server.</summary>
    public async Task<TrackerGate<ImportRunView>> ReportAsync(Guid userId, Guid runId, CancellationToken cancellationToken) =>
        await db.Set<ImportRunRow>().AsNoTracking().SingleOrDefaultAsync(run => run.Id == runId, cancellationToken) is { } found
            ? await scope.GatedAsync(
                userId, found.ProjectId, Contribute,
                async _ => await ViewOfAsync(found, await DroppedAsync(found.Id, cancellationToken), cancellationToken),
                cancellationToken)
            : new TrackerGate<ImportRunView>.Unreachable();

    /// <summary>A project's past and running imports, newest first.</summary>
    public Task<TrackerGate<IReadOnlyList<ImportRunSummary>>> ListAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute, project => SummariesAsync(project.Id, cancellationToken), cancellationToken);

    /// <summary>
    /// Either refuses, or leaves a committed <c>RUNNING</c> row and dispatches it: a run dispatched before the commit would
    /// look for a row no other connection can see. A replayed key is answered before anything is read from the source, so a
    /// retry of one intent costs no second read.
    /// </summary>
    private async Task<ImportStart> AcceptAsync(
        Guid userId, ProjectEntity project, ImportStartBody body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var intent = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey;
        if (intent?.Length > MaxIdempotencyKey)
        {
            return new ImportStart.Invalid(
                FieldErrors.One("Idempotency-Key", $"Send a key of at most {MaxIdempotencyKey} characters."));
        }

        if (await ReplayAsync(project.Id, intent, cancellationToken) is { } replay)
        {
            return replay;
        }

        if (!ImportRunRules.TryConfirm(body, out var confirmed, out var shape))
        {
            return new ImportStart.Invalid(shape);
        }

        if (await db.AlreadyImportedAsync(project.Id, confirmed.Connection, confirmed.SourceProjectKey, cancellationToken))
        {
            return new ImportStart.AlreadyImported(confirmed.SourceProjectKey);
        }

        if (await RefusedBySourceAsync(project.Id, confirmed, cancellationToken) is { } errors)
        {
            return new ImportStart.Invalid(errors);
        }

        var run = ImportRunRow.Start(
            ids.NewId(), CompanyId, project.Id, confirmed.Connection.Provider.ToString(), confirmed.Connection.SiteUrl,
            confirmed.Connection.AccountEmail, confirmed.SourceProjectKey, confirmed.Options.LabelPerSprint,
            confirmed.Options.PreserveBacklogOrder, userId, intent, time.GetUtcNow());
        db.Add(run);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            db.ChangeTracker.Clear();
            return await ReplayAsync(project.Id, intent, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its run is not readable.");
        }

        dispatches.Writer.TryWrite(new ImportDispatch(
            CompanyId, run.Id, project.Id, userId, confirmed, Activity.Current?.Context ?? default));
        LogAccepted(run.Id, project.Id);
        return new ImportStart.Accepted(await ViewOfAsync(run, [], cancellationToken));
    }

    /// <summary>
    /// The run this key started, or null. A key that started another project's run is refused and not answered with that run:
    /// the caller was gated on this project only.
    /// </summary>
    private async Task<ImportStart?> ReplayAsync(Guid projectId, string? intent, CancellationToken cancellationToken)
    {
        if (intent is null
            || await db.Set<ImportRunRow>().AsNoTracking()
                .SingleOrDefaultAsync(run => run.CreatedIdempotencyKey == intent, cancellationToken) is not { } already)
        {
            return null;
        }

        return already.ProjectId == projectId
            ? new ImportStart.Replayed(
                await ViewOfAsync(already, await DroppedAsync(already.Id, cancellationToken), cancellationToken))
            : new ImportStart.Invalid(FieldErrors.One(
                "Idempotency-Key", "That key has already started an import into another project. Send a new one."));
    }

    /// <summary>
    /// The refusals that need the source and not its snapshot: one request each against definitions, where the snapshot is
    /// minutes against every issue. Null when there are none.
    /// </summary>
    private async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>?> RefusedBySourceAsync(
        Guid projectId, ConfirmedImport confirmed, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var statusIds = await db.Set<IssueStatusRow>()
            .Where(status => status.ProjectId == projectId)
            .Select(status => status.Id)
            .ToHashSetAsync(cancellationToken);
        if (ImportRunRules.ForeignTargets(confirmed.Mapping, statusIds) is { } foreign)
        {
            errors.Add("statusMapping", foreign);
        }

        var connection = confirmed.Connection;
        var sourceStatuses = await sources.CallAsync(
            connection,
            source => source.StatusNamesAsync(connection, confirmed.SourceProjectKey, cancellationToken),
            cancellationToken);
        if (ImportRunRules.Unmapped(sourceStatuses, confirmed.Mapping) is { } unmapped)
        {
            errors.Add("statusMapping", unmapped);
        }

        var sourceIssues = await sources.IssueCountAsync(connection, confirmed.SourceProjectKey, cancellationToken);
        if (sourceIssues > settings.Value.MaxIssues)
        {
            errors.Add("sourceProjectKey", ImportRunRules.OverCap(sourceIssues, settings.Value.MaxIssues));
        }

        return errors.IsEmpty ? null : errors.ToDictionary();
    }

    private async Task<IReadOnlyList<ImportRunSummary>> SummariesAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var runs = await db.Set<ImportRunRow>().AsNoTracking()
            .Where(run => run.ProjectId == projectId)
            .OrderByDescending(run => run.StartedAt).ThenByDescending(run => run.Id)
            .ToListAsync(cancellationToken);
        var runIds = runs.Select(run => run.Id).ToList();
        var dropped = await db.Set<ImportDroppedFieldRow>()
            .Where(field => runIds.Contains(field.ImportRunId))
            .GroupBy(field => field.ImportRunId)
            .Select(group => new { RunId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.RunId, group => group.Count, cancellationToken);
        return
        [
            .. runs.Select(run => new ImportRunSummary(
                dropped.GetValueOrDefault(run.Id), run.Id, run.IssuesImported, run.LabelsCreated,
                Enum.Parse<ImportProvider>(run.Provider), run.SiteUrl, run.SourceProjectKey, Instant.Of(run.StartedAt),
                Enum.Parse<ImportRunStatus>(run.Status),
                ImportReportColumns.Parse<AppliedStatusMapping>(run.StatusMapping).Count)),
        ];
    }

    private async Task<IReadOnlyList<DroppedField>> DroppedAsync(Guid runId, CancellationToken cancellationToken) =>
        await db.Set<ImportDroppedFieldRow>()
            .Where(field => field.ImportRunId == runId)
            .OrderBy(field => field.Position).ThenBy(field => field.FieldName)
            .Select(field => new DroppedField(field.FieldType, field.FieldName, field.Reason, field.ValueCount))
            .ToListAsync(cancellationToken);

    /// <summary>
    /// The report, read off the run and its rows alone, so it still reads with the source gone. Who started it is null when
    /// the account no longer resolves.
    /// </summary>
    private async Task<ImportRunView> ViewOfAsync(
        ImportRunRow run, IReadOnlyList<DroppedField> dropped, CancellationToken cancellationToken)
    {
        var startedBy = run.StartedBy is { } userId
            ? (await people.ResolveAsync(CompanyId, [userId], cancellationToken)).GetValueOrDefault(userId)
            : null;
        return new ImportRunView(
            run.AccountEmail, run.BacklogOrderPreserved, run.CommentsImported, dropped, run.DroppedValueCount,
            run.FailureReason, Instant.Of(run.FinishedAt), run.Id, run.IssuesImported, run.LabelPerSprint, run.LabelsCreated,
            ImportReportColumns.Parse<ImportedPerson>(run.People), run.ProjectId, Enum.Parse<ImportProvider>(run.Provider),
            run.ReleasesCreated, run.SiteUrl, run.SourceProjectKey, Instant.Of(run.StartedAt), startedBy,
            Enum.Parse<ImportRunStatus>(run.Status),
            ImportReportColumns.Parse<AppliedStatusMapping>(run.StatusMapping));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Import run {RunId} accepted for project {ProjectId}")]
    private partial void LogAccepted(Guid runId, Guid projectId);
}
