using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRow = Tcms.Tracker.Persistence.Runbook;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>
/// An area's runbook (plan 045): its reads and its three saves, all for <c>project:contribute</c>. Every save adds a revision
/// and nothing is deleted.
/// </summary>
/// <remarks>
/// Every save locks the runbook's row, so two saves of one runbook take turns: the second reads what the first wrote, and
/// <c>replaces</c> and the next test number are judged against it.
/// </remarks>
internal sealed partial class RunbookService(
    TcmsDbContext db,
    ProjectScope scope,
    RunbookReader reader,
    ReleaseFacts facts,
    IProjectClassification classification,
    TrackerAudit audit,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<RunbookService> logger)
{
    private const string Contribute = "project:contribute";
    private const string NotesOperation = "notes";
    private const string AddOperation = "add";
    private const string UpdateOperation = "update";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<RunbookOutcome>> ListAsync(Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        scope.GatedAsync<RunbookOutcome>(
            userId, projectId, Contribute,
            async _ => new RunbookOutcome.Listed(await reader.ListAsync(
                projectId, (await AreasAsync(projectId, cancellationToken)).Areas, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<RunbookOutcome>> ReadAsync(
        Guid userId, Guid projectId, Guid? areaId, CancellationToken cancellationToken) =>
        OnAreaAsync(
            userId, projectId, areaId,
            async name => new RunbookOutcome.Read(
                await reader.ReadAsync(userId, projectId, areaId, name, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<RunbookOutcome>> RevisionsAsync(
        Guid userId, Guid projectId, Guid? areaId, Guid? testId, CancellationToken cancellationToken) =>
        OnAreaAsync(
            userId, projectId, areaId,
            async _ => await reader.RevisionsAsync(projectId, areaId, testId, cancellationToken) is { } history
                ? new RunbookOutcome.History(history)
                : new RunbookOutcome.NotFound(),
            cancellationToken);

    public Task<TrackerGate<RunbookOutcome>> SetNotesAsync(
        Guid userId, Guid projectId, Guid? areaId, RunbookNotesBody? body, CancellationToken cancellationToken) =>
        OnAreaAsync(
            userId, projectId, areaId,
            _ => TracedAsync(
                userId, projectId, NotesOperation,
                () => RunbookRules.TryReadNotes(body, out var content, out var refused)
                    ? SaveNotesAsync(userId, projectId, areaId, content, cancellationToken)
                    : Task.FromResult<RunbookOutcome>(new RunbookOutcome.Invalid(refused))),
            cancellationToken);

    public Task<TrackerGate<RunbookOutcome>> AddTestAsync(
        Guid userId, Guid projectId, Guid? areaId, RunbookTestBody? body, CancellationToken cancellationToken) =>
        OnAreaAsync(
            userId, projectId, areaId,
            _ => TracedAsync(
                userId, projectId, AddOperation,
                () => RunbookRules.TryReadTest(body, replacing: false, out var content, out var refused)
                    ? CreateTestAsync(userId, projectId, areaId, content, cancellationToken)
                    : Task.FromResult<RunbookOutcome>(new RunbookOutcome.Invalid(refused))),
            cancellationToken);

    /// <summary>A test is addressed on its own, so the project to gate is its runbook's; an unknown test is unreachable.</summary>
    public async Task<TrackerGate<RunbookOutcome>> UpdateTestAsync(
        Guid userId, Guid testId, RunbookTestBody? body, CancellationToken cancellationToken)
    {
        var owner = await db.Set<RunbookTestRow>().AsNoTracking()
            .Where(test => test.Id == testId)
            .Join(db.Set<RunbookRow>(), test => test.RunbookId, runbook => runbook.Id, (_, runbook) => runbook)
            .SingleOrDefaultAsync(cancellationToken);
        if (owner is null)
        {
            return new TrackerGate<RunbookOutcome>.Unreachable();
        }

        return await scope.GatedAsync(
            userId, owner.ProjectId, Contribute,
            _ => TracedAsync(
                userId, owner.ProjectId, UpdateOperation,
                () => RunbookRules.TryReadTest(body, replacing: true, out var content, out var refused)
                    ? ReplaceTestAsync(userId, owner, testId, content, cancellationToken)
                    : Task.FromResult<RunbookOutcome>(new RunbookOutcome.Invalid(refused))),
            cancellationToken);
    }

    /// <summary>The project gate, then the area: null is "No area", anything else has to be a live area of the project.</summary>
    private Task<TrackerGate<RunbookOutcome>> OnAreaAsync(
        Guid userId,
        Guid projectId,
        Guid? areaId,
        Func<string?, Task<RunbookOutcome>> work,
        CancellationToken cancellationToken) =>
        scope.GatedAsync(
            userId, projectId, Contribute,
            async _ =>
            {
                if (areaId is null)
                {
                    return await work(null);
                }

                var area = (await AreasAsync(projectId, cancellationToken)).Areas.SingleOrDefault(each => each.Id == areaId);
                return area is null ? new RunbookOutcome.NotFound() : await work(area.Name);
            },
            cancellationToken);

    private async Task<SortingLists> AreasAsync(Guid projectId, CancellationToken cancellationToken) =>
        SortingLists.Of(await classification.VocabularyAsync(projectId, cancellationToken));

    private async Task<RunbookOutcome> TracedAsync(
        Guid userId, Guid projectId, string operation, Func<Task<RunbookOutcome>> work)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.RunbookSaveSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        activity?.SetTag(TrackerTelemetry.OperationTag, operation);
        try
        {
            var outcome = await work();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<RunbookOutcome> SaveNotesAsync(
        Guid userId, Guid projectId, Guid? areaId, NotesContent content, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var runbook = await LockOrCreateAsync(userId, projectId, areaId, cancellationToken);
        if (runbook.NotesRevisionId != content.Replaces)
        {
            return new RunbookOutcome.Changed();
        }

        var revision = RunbookRevisionRow.OfNotes(
            ids.NewId(), CompanyId, runbook.Id, content.Body, userId, token.Token is not null, time.GetUtcNow());
        db.Add(revision);
        runbook.SetNotes(revision.Id);
        Record(projectId, userId, runbook.Id, revision.Id, testKey: null);
        await db.SaveChangesAsync(cancellationToken);
        var saved = await reader.SavedNotesAsync(revision, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSaved(runbook.Id, projectId, revision.Id, NotesOperation);
        return new RunbookOutcome.NotesSaved(saved);
    }

    private async Task<RunbookOutcome> CreateTestAsync(
        Guid userId, Guid projectId, Guid? areaId, TestContent content, CancellationToken cancellationToken)
    {
        var (carries, refused) = await ResolveAsync(projectId, content, cancellationToken);
        if (!refused.IsEmpty)
        {
            return new RunbookOutcome.Invalid(refused.ToDictionary());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var runbook = await LockOrCreateAsync(userId, projectId, areaId, cancellationToken);
        if (!content.Retired && await IsFullAsync(runbook.Id, cancellationToken))
        {
            return new RunbookOutcome.Full();
        }

        var now = time.GetUtcNow();
        var revisionId = ids.NewId();
        var test = RunbookTestRow.Create(
            ids.NewId(), CompanyId, runbook.Id, runbook.TakeTestNumber(), revisionId, content.StackId, content.EveryRun,
            content.Retired, now);
        db.Add(test);
        var saved = await SaveTextAsync(
            userId, projectId, areaId, test, revisionId, content, carries, AddOperation, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSaved(runbook.Id, projectId, revisionId, AddOperation);
        return new RunbookOutcome.TestAdded(saved);
    }

    private async Task<RunbookOutcome> ReplaceTestAsync(
        Guid userId,
        RunbookRow owner,
        Guid testId,
        TestContent content,
        CancellationToken cancellationToken)
    {
        var (projectId, runbookId) = (owner.ProjectId, owner.Id);
        var (carries, refused) = await ResolveAsync(projectId, content, cancellationToken);
        if (!refused.IsEmpty)
        {
            return new RunbookOutcome.Invalid(refused.ToDictionary());
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM runbook WHERE id = {runbookId} FOR NO KEY UPDATE", cancellationToken);
        var test = await db.Set<RunbookTestRow>().SingleAsync(row => row.Id == testId, cancellationToken);
        if (test.RevisionId != content.Replaces)
        {
            return new RunbookOutcome.Changed();
        }

        if (test.RetiredAt is not null && !content.Retired && await IsFullAsync(runbookId, cancellationToken))
        {
            return new RunbookOutcome.Full();
        }

        var now = time.GetUtcNow();
        var revisionId = ids.NewId();
        test.Save(revisionId, content.StackId, content.EveryRun, content.Retired, now);
        var saved = await SaveTextAsync(
            userId, projectId, owner.AreaId, test, revisionId, content, carries, UpdateOperation, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogSaved(runbookId, projectId, revisionId, UpdateOperation);
        return new RunbookOutcome.TestSaved(saved);
    }

    /// <summary>The test's new revision and its audit row, saved with the change to the test itself.</summary>
    private async Task<Http.Contract.RunbookTest> SaveTextAsync(
        Guid userId,
        Guid projectId,
        Guid? areaId,
        RunbookTestRow test,
        Guid revisionId,
        TestContent content,
        IReadOnlyList<StoredCarry> carries,
        string operation,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var revision = RunbookRevisionRow.OfTest(
            revisionId, CompanyId, test.RunbookId, test.Id, content.Title, content.Body, RevisionColumns.ToJson(carries),
            RevisionColumns.ToJson(content.CaseKeys), userId, token.Token is not null, now);
        db.Add(revision);
        Record(projectId, userId, test.RunbookId, revision.Id, test.Key);
        await db.SaveChangesAsync(cancellationToken);
        return await reader.SavedTestAsync(userId, projectId, areaId, test, revision, cancellationToken);
    }

    /// <summary>
    /// The runbook of the area, locked until the transaction ends, inserted first if the area has none. The insert waits for a
    /// concurrent first save and then does nothing, so both find the one row.
    /// </summary>
    private async Task<RunbookRow> LockOrCreateAsync(
        Guid userId, Guid projectId, Guid? areaId, CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO runbook (id, company_id, project_id, area_id, created_at, created_by)
             VALUES ({ids.NewId()}, {CompanyId}, {projectId}, {areaId}, {time.GetUtcNow()}, {userId})
             ON CONFLICT DO NOTHING
             """,
            cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"SELECT id FROM runbook WHERE project_id = {projectId} AND area_id IS NOT DISTINCT FROM {areaId} FOR NO KEY UPDATE",
            cancellationToken);
        return await db.Set<RunbookRow>()
            .SingleAsync(runbook => runbook.ProjectId == projectId && runbook.AreaId == areaId, cancellationToken);
    }

    private async Task<bool> IsFullAsync(Guid runbookId, CancellationToken cancellationToken) =>
        await db.Set<RunbookTestRow>()
            .CountAsync(test => test.RunbookId == runbookId && test.RetiredAt == null, cancellationToken)
        >= RunbookRules.MaxLiveTests;

    /// <summary>
    /// What the test names, asked of the project: each carried issue by id, and the members naming something it does not
    /// have. A check's id and text are stored as sent, whatever the sheets say.
    /// </summary>
    private async Task<(IReadOnlyList<StoredCarry> Carries, FieldErrors Refused)> ResolveAsync(
        Guid projectId, TestContent content, CancellationToken cancellationToken)
    {
        var refused = new FieldErrors();
        var keys = content.Carries.Select(carry => carry.IssueKey).Distinct(StringComparer.Ordinal).ToList();
        var issues = await db.LiveIssues().AsNoTracking()
            .Where(issue => issue.ProjectId == projectId && keys.Contains(issue.IssueKey))
            .ToDictionaryAsync(issue => issue.IssueKey, issue => issue.Id, StringComparer.Ordinal, cancellationToken);
        var carries = new List<StoredCarry>(content.Carries.Count);
        for (var index = 0; index < content.Carries.Count; index++)
        {
            var carry = content.Carries[index];
            if (issues.TryGetValue(carry.IssueKey, out var issueId))
            {
                carries.Add(new StoredCarry(issueId, carry.CheckId, carry.CheckText));
            }
            else
            {
                refused.Add($"carries[{index}].issueKey", "This project has no issue with that key.");
            }
        }

        if ((await facts.LiveCaseKeysAsync(projectId, content.CaseKeys, cancellationToken)).Count < content.CaseKeys.Count)
        {
            refused.Add("caseKeys", "Name only test cases of this project.");
        }

        if (content.StackId is { } stackId
            && !await db.Set<StackRow>()
                .AnyAsync(stack => stack.Id == stackId && stack.ProjectId == projectId, cancellationToken))
        {
            refused.Add("stackId", "Choose a stack of this project.");
        }

        return (carries, refused);
    }

    private void Record(Guid projectId, Guid userId, Guid runbookId, Guid revisionId, string? testKey) =>
        audit.Record(
            projectId, userId, "runbook.saved", "runbook", runbookId,
            new JsonObject { ["revisionId"] = revisionId, ["testKey"] = testKey }, time.GetUtcNow());

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Saved runbook {RunbookId} of project {ProjectId}: revision {RevisionId}, operation {Operation}")]
    private partial void LogSaved(Guid runbookId, Guid projectId, Guid revisionId, string operation);
}
