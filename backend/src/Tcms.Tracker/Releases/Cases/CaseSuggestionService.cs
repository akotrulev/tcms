using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ProjectEntity = Tcms.Project.Persistence.Project;
using SuggestionRow = Tcms.Tracker.Persistence.IssueCaseSuggestion;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// Existing test cases put forward for an issue (plan 047): listed with <c>project:read</c>, filed with <c>issue:write</c> by
/// anyone holding it, decided with <c>issue:write</c> by a signed-in person only, and their material read with
/// <c>project:contribute</c>.
/// </summary>
/// <remarks>
/// Both writes lock the issue's row first, so the cap on waiting suggestions holds and a suggestion is decided once
/// however many callers come at the same moment. A suggestion whose case is deleted or already linked is hidden from the
/// list and takes no place under the cap: nobody could decide it to free the place.
/// </remarks>
internal sealed partial class CaseSuggestionService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IssueCaseLinks links,
    ReleaseFacts facts,
    SuggestionMaterialReader materials,
    TrackerAudit audit,
    IPeopleDirectory people,
    ITokenContext token,
    ICompanyContext companyContext,
    IIdGenerator ids,
    TimeProvider time,
    ILogger<CaseSuggestionService> logger)
{
    private const string Read = "project:read";
    private const string WriteIssue = "issue:write";
    private const string Contribute = "project:contribute";

    private const string AddedOutcome = "added";
    private const string SkippedOutcome = "skipped";
    private const string AcceptedOutcome = "accepted";
    private const string RejectedOutcome = "rejected";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<TrackerGate<CaseSuggestionOutcome>> ListAsync(Guid userId, string key, CancellationToken cancellationToken) =>
        OnIssueAsync(
            userId, key, Read, personOnly: false,
            async (_, issue) => new CaseSuggestionOutcome.Listed(await WaitingViewsAsync(issue, cancellationToken)),
            cancellationToken);

    public Task<TrackerGate<CaseSuggestionOutcome>> SuggestAsync(
        Guid userId, string key, CaseSuggestionsBody? body, CancellationToken cancellationToken) =>
        OnIssueAsync(
            userId, key, WriteIssue, personOnly: false,
            (project, issue) => SuggestionRules.TryRead(body, out var lines, out var refused)
                ? FileAsync(userId, project, issue, lines, cancellationToken)
                : Task.FromResult<CaseSuggestionOutcome>(new CaseSuggestionOutcome.Invalid(refused)),
            cancellationToken);

    public Task<TrackerGate<CaseSuggestionOutcome>> DecideAsync(
        Guid userId, string key, Guid suggestionId, bool accept, CancellationToken cancellationToken) =>
        OnIssueAsync(
            userId, key, WriteIssue, personOnly: true,
            (project, issue) => AnswerAsync(userId, project, issue, suggestionId, accept, cancellationToken),
            cancellationToken);

    public Task<TrackerGate<CaseSuggestionOutcome>> MaterialAsync(
        Guid userId, string key, CancellationToken cancellationToken) =>
        OnIssueAsync(
            userId, key, Contribute, personOnly: false,
            async (_, issue) => new CaseSuggestionOutcome.Material(await materials.ReadAsync(issue, cancellationToken)),
            cancellationToken);

    /// <summary>
    /// Reach, then the person where one is asked for, then the key: a token is told that only a person decides, whatever
    /// keys it holds.
    /// </summary>
    private async Task<TrackerGate<CaseSuggestionOutcome>> OnIssueAsync(
        Guid userId,
        string key,
        string permission,
        bool personOnly,
        Func<ProjectEntity, IssueRow, Task<CaseSuggestionOutcome>> work,
        CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue
            || await scope.VisibleAsync(userId, issue.ProjectId, cancellationToken) is not { } project)
        {
            return new TrackerGate<CaseSuggestionOutcome>.Unreachable();
        }

        if (personOnly && token.Token is not null)
        {
            return new TrackerGate<CaseSuggestionOutcome>.Allowed(new CaseSuggestionOutcome.PersonRequired());
        }

        return await access.CanDoAsync(userId, project.Id, permission, cancellationToken)
            ? new TrackerGate<CaseSuggestionOutcome>.Allowed(await work(project, issue))
            : new TrackerGate<CaseSuggestionOutcome>.Denied();
    }

    private async Task<IReadOnlyList<CaseSuggestion>> WaitingViewsAsync(IssueRow issue, CancellationToken cancellationToken)
    {
        var rows = await db.Set<SuggestionRow>().AsNoTracking()
            .Where(row => row.IssueId == issue.Id && row.Status == SuggestionRow.Pending)
            .ToListAsync(cancellationToken);
        var shown = await ShownAsync(
            issue, rows, await links.LinkedIdsAsync(issue.Id, cancellationToken), cancellationToken);
        var authors = await people.ResolveAsync(
            CompanyId, shown.Select(pair => pair.Row.CreatedBy).ToHashSet(), cancellationToken);
        return shown
            .OrderBy(pair => pair.Case.Key, StringComparer.Ordinal)
            .Select(pair => new CaseSuggestion(
                pair.Case.Id,
                pair.Case.Key,
                pair.Case.Title,
                Instant.Of(pair.Row.CreatedAt),
                authors.GetValueOrDefault(pair.Row.CreatedBy),
                pair.Row.Id,
                pair.Row.Reason))
            .ToList();
    }

    /// <summary>The waiting suggestions a person can decide: the case is live and not linked yet.</summary>
    private async Task<IReadOnlyList<(SuggestionRow Row, CaseRef Case)>> ShownAsync(
        IssueRow issue,
        IEnumerable<SuggestionRow> rows,
        IReadOnlyList<Guid> linked,
        CancellationToken cancellationToken)
    {
        var unlinked = rows.Where(row => row.Status == SuggestionRow.Pending && !linked.Contains(row.CaseId)).ToList();
        var live = await facts.CasesOfAsync(issue.ProjectId, unlinked.Select(row => row.CaseId).ToList(), cancellationToken);
        return unlinked.Where(row => live.ContainsKey(row.CaseId)).Select(row => (row, live[row.CaseId])).ToList();
    }

    private async Task<CaseSuggestionOutcome> FileAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        IReadOnlyList<SuggestionLine> lines,
        CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.CaseSuggestSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, project.Id);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var judged = await AddJudgedAsync(userId, project.Id, issue, lines, cancellationToken);
            var added = judged.Count(line => line.Skipped is null);
            Count(AddedOutcome, added);
            Count(SkippedOutcome, judged.Count - added);
            LogSuggested(added, judged.Count - added, issue.Id, project.Id);
            return new CaseSuggestionOutcome.Suggested(new CaseSuggestionsOutcome(judged
                .Select(line => new Items(line.Skipped is null, line.Line.CaseKey, line.Skipped))
                .ToList()));
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>One transaction: what the issue already has is read under its lock, and the rows that pass are added.</summary>
    private async Task<IReadOnlyList<Judgement>> AddJudgedAsync(
        Guid userId,
        Guid projectId,
        IssueRow issue,
        IReadOnlyList<SuggestionLine> lines,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(issue.Id, cancellationToken);
        var rows = await db.Set<SuggestionRow>().AsNoTracking()
            .Where(row => row.IssueId == issue.Id)
            .ToListAsync(cancellationToken);
        var linked = await links.LinkedIdsAsync(issue.Id, cancellationToken);
        var cases = await materials.StandingsAsync(
            projectId,
            lines.Select(line => line.CaseKey).ToList(),
            linked,
            rows.ToDictionary(row => row.CaseId, row => row.Status),
            cancellationToken);
        var waiting = (await ShownAsync(issue, rows, linked, cancellationToken)).Count;
        var judged = SuggestionRules.Judge(lines, cases, waiting);

        var now = time.GetUtcNow();
        db.AddRange(judged
            .Where(line => line.CaseId is not null)
            .Select(line => SuggestionRow.Suggest(
                ids.NewId(), CompanyId, projectId, issue.Id, line.CaseId!.Value, line.Line.Reason, userId,
                token.Token?.TokenId, now)));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return judged;
    }

    private async Task<CaseSuggestionOutcome> AnswerAsync(
        Guid userId,
        ProjectEntity project,
        IssueRow issue,
        Guid suggestionId,
        bool accept,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await LockAsync(issue.Id, cancellationToken);
        if (await db.Set<SuggestionRow>()
                .SingleOrDefaultAsync(row => row.Id == suggestionId && row.IssueId == issue.Id, cancellationToken)
            is not { } suggestion)
        {
            return new CaseSuggestionOutcome.NotFound();
        }

        switch (SuggestionRules.Decide(suggestion.Status, accept))
        {
            case SuggestionDecision.Refuse:
                LogRefused(suggestion.Id, suggestion.Status, issue.Id, project.Id);
                return new CaseSuggestionOutcome.AlreadyDecided();
            case SuggestionDecision.Repeat:
                return new CaseSuggestionOutcome.Decided(await links.ViewsAsync(project.Id, issue.Id, cancellationToken));
        }

        var live = await facts.CasesOfAsync(project.Id, [suggestion.CaseId], cancellationToken);
        if (accept && live.Count == 0)
        {
            return new CaseSuggestionOutcome.NotFound();
        }

        var now = time.GetUtcNow();
        suggestion.Decide(accept, userId, now);
        if (accept)
        {
            await links.AddMissingAsync(issue.Id, [suggestion.CaseId], cancellationToken);
        }

        audit.Record(
            project.Id,
            userId,
            accept ? "issue.case_suggestion_accepted" : "issue.case_suggestion_rejected",
            "issue",
            issue.Id,
            new JsonObject
            {
                ["key"] = issue.IssueKey,
                ["caseId"] = suggestion.CaseId.ToString(),
                ["caseKey"] = live.GetValueOrDefault(suggestion.CaseId)?.Key,
            },
            now);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race)
            when (race.InnerException is PostgresException { ConstraintName: IssueCaseLinks.LinkKey })
        {
            return new CaseSuggestionOutcome.Stale();
        }

        var views = await links.ViewsAsync(project.Id, issue.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        var outcome = accept ? AcceptedOutcome : RejectedOutcome;
        Count(outcome, 1);
        LogDecided(outcome, suggestion.Id, issue.Id, project.Id);
        return new CaseSuggestionOutcome.Decided(views);
    }

    private Task LockAsync(Guid issueId, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlAsync($"SELECT id FROM issue WHERE id = {issueId} FOR NO KEY UPDATE", cancellationToken);

    private static void Count(string outcome, int suggestions)
    {
        if (suggestions > 0)
        {
            TrackerTelemetry.CaseSuggestions.Add(
                suggestions, new KeyValuePair<string, object?>(TelemetryAttributes.Outcome, outcome));
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Added {Added} and skipped {Skipped} case suggestions for issue {IssueId} of project {ProjectId}")]
    private partial void LogSuggested(int added, int skipped, Guid issueId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Case suggestion {SuggestionId} {Outcome} on issue {IssueId} of project {ProjectId}")]
    private partial void LogDecided(string outcome, Guid suggestionId, Guid issueId, Guid projectId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Case suggestion {SuggestionId} stands as {Status} on issue {IssueId} of project {ProjectId}")]
    private partial void LogRefused(Guid suggestionId, string status, Guid issueId, Guid projectId);
}
