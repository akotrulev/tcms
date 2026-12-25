using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using SuggestionRow = Tcms.Tracker.Persistence.IssueCaseSuggestion;
using VerificationLinkRow = Tcms.Tracker.Persistence.VerificationLink;

namespace Tcms.Tracker.Releases.Cases;

/// <summary>
/// The linked cases of the issues of one release and how each did for it (plan 047). Results come from the runs themselves,
/// never from the reporting projection, so one recorded a moment ago is here. A fixed number of queries whatever the number
/// of issues. Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class ReleaseCaseReader(TcmsDbContext db, IPeopleDirectory people, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The case counts of every listed issue, by issue id.</summary>
    public async Task<IReadOnlyDictionary<Guid, CaseCounts>> CountsAsync(
        ReleaseRow release,
        string stackName,
        ReleaseIssues held,
        IssueCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var subjects = held.Listed.Select(issue => new Subject(issue, held.Tasks[issue.Id].ToList())).ToList();
        var issueIds = subjects.Select(subject => subject.Issue.Id).ToList();
        var links = await LinksAsync(subjects, cancellationToken);
        var waiting = await WaitingSuggestionsAsync(issueIds, cancellationToken);
        var proposals = await PendingProposalsAsync(issueIds, cancellationToken);
        var live = await LiveCasesAsync(
            release.ProjectId,
            links.SelectMany(under => under).Concat(waiting.SelectMany(under => under)),
            cancellationToken);
        var judged = await JudgeAsync(release, stackName, subjects, links, live, catalogue, cancellationToken);
        return subjects.ToDictionary(
            subject => subject.Issue.Id,
            subject =>
            {
                var own = links[subject.Issue.Id].ToHashSet();
                return CaseResultRules.CountsOf(
                    judged[subject.Issue.Id].Select(item => (item.Case.Id, item.Outcome)).ToList(),
                    waiting[subject.Issue.Id].Count(caseId => live.ContainsKey(caseId) && !own.Contains(caseId))
                        + proposals.GetValueOrDefault(subject.Issue.Id));
            });
    }

    /// <summary>One listed issue's cases and results, the suggested verdict and the run already made for them.</summary>
    /// <param name="tasks">The tasks the release lists under the issue, whose links are the issue's too.</param>
    public async Task<ReleaseIssueCases> CasesAsync(
        ReleaseRow release,
        string stackName,
        IssueRow issue,
        IReadOnlyList<IssueRow> tasks,
        IssueCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var subjects = new[] { new Subject(issue, tasks) };
        var links = await LinksAsync(subjects, cancellationToken);
        var live = await LiveCasesAsync(release.ProjectId, links.SelectMany(under => under), cancellationToken);
        var judged = (await JudgeAsync(release, stackName, subjects, links, live, catalogue, cancellationToken))[issue.Id];
        var testers = await people.ResolveAsync(
            CompanyId,
            judged.Select(item => item.Result?.ExecutedBy).OfType<Guid>().ToHashSet(),
            cancellationToken);
        return new ReleaseIssueCases(
            cases: judged.Select(item => ViewOf(item, testers)).ToList(),
            openRun: await OpenRunAsync(release, stackName, judged.Select(item => item.Case.Id), cancellationToken),
            suggestedResult: CaseResultRules.SuggestedOf(
                KindOf(issue, catalogue), judged.Select(item => item.Outcome).ToList()));
    }

    private static ReleaseCase ViewOf(Judged item, IReadOnlyDictionary<Guid, UserRef> testers) =>
        new(
            caseId: item.Case.Id,
            caseKey: item.Case.Key,
            executedAt: Instant.Of(item.Result?.ExecutedAt),
            executedBy: item.Result?.ExecutedBy is { } tester ? testers.GetValueOrDefault(tester) : null,
            lifecycleStatus: Enum.Parse<LifecycleStatus>(item.Case.LifecycleStatus),
            outcome: item.Outcome,
            runId: item.Result?.RunId,
            runKey: item.Result?.RunKey,
            statusKind: item.Result is { } result ? CaseResultRules.KindOf(result) : null,
            title: item.Case.Title);

    private static IssueStatusKind KindOf(IssueRow issue, IssueCatalogue catalogue) =>
        IssueCatalogue.KindOf(catalogue.Statuses[issue.StatusId]);

    /// <summary>
    /// Each subject's live linked cases with the result that counts and the outcome it reads as, by case key and by the
    /// subject's issue id. A fixed number of queries whatever the number of subjects.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Judged>>> JudgedAsync(
        ReleaseRow release,
        string stackName,
        IReadOnlyList<Subject> subjects,
        IssueCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var links = await LinksAsync(subjects, cancellationToken);
        var live = await LiveCasesAsync(release.ProjectId, links.SelectMany(under => under), cancellationToken);
        return await JudgeAsync(release, stackName, subjects, links, live, catalogue, cancellationToken);
    }

    /// <summary>The unfinished runs of the release's version and stack that hold any of the cases, newest first.</summary>
    public async Task<IReadOnlyList<UnfinishedRun>> UnfinishedRunsAsync(
        ReleaseRow release, string stackName, IReadOnlyCollection<Guid> caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Count == 0)
        {
            return [];
        }

        var held = await db.Database.SqlQueryRaw<OpenRunRow>(
            """
            SELECT r.id AS "RunId", r.key AS "RunKey", r.release_stack AS "RunStack", e.case_id AS "CaseId"
              FROM test_run r
              JOIN test_execution e ON e.run_id = r.id
             WHERE r.project_id = @project
               AND r.release_version = @version
               AND r.status IN ('NOT_STARTED', 'IN_PROGRESS')
               AND r.deleted_at IS NULL
               AND e.case_id = ANY(@cases)
             ORDER BY r.created_at DESC, r.id DESC
            """,
            new NpgsqlParameter<Guid>("project", release.ProjectId),
            new NpgsqlParameter<string>("version", release.Version),
            new NpgsqlParameter<Guid[]>("cases", [.. caseIds])).ToListAsync(cancellationToken);
        if (held.Count == 0)
        {
            return [];
        }

        var onlyStack = await IsOnlyStackAsync(release, cancellationToken);
        return held
            .Where(row => CaseResultRules.IsOfTheStack(row.RunStack, stackName, onlyStack))
            .GroupBy(row => (row.RunId, row.RunKey))
            .Select(run => new UnfinishedRun(run.Key.RunId, run.Key.RunKey, run.Select(row => row.CaseId).ToHashSet()))
            .ToList();
    }

    private async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Judged>>> JudgeAsync(
        ReleaseRow release,
        string stackName,
        IReadOnlyList<Subject> subjects,
        ILookup<Guid, Guid> links,
        IReadOnlyDictionary<Guid, LinkedCaseRow> live,
        IssueCatalogue catalogue,
        CancellationToken cancellationToken)
    {
        var caseIds = subjects.SelectMany(subject => links[subject.Issue.Id]).Where(live.ContainsKey).Distinct().ToArray();
        var executions = await ExecutionsAsync(release, caseIds, cancellationToken);
        var onlyStack = executions.Count > 0 && await IsOnlyStackAsync(release, cancellationToken);
        var moves = await VerdictMovesAsync(release.Id, cancellationToken);
        return subjects.ToDictionary(
            subject => subject.Issue.Id,
            subject =>
            {
                var cutOff = CaseResultRules.CutOffOf(
                    KindOf(subject.Issue, catalogue), subject.Issue.StatusEnteredAt, moves[subject.Issue.Id]);
                return (IReadOnlyList<Judged>)links[subject.Issue.Id]
                    .Where(live.ContainsKey)
                    .Select(caseId => live[caseId])
                    .OrderBy(linked => linked.Key, StringComparer.Ordinal)
                    .Select(linked =>
                    {
                        var ofTheStack = executions[linked.Id]
                            .Where(execution => CaseResultRules.IsOfTheStack(execution.RunStack, stackName, onlyStack))
                            .ToList();
                        var result = CaseResultRules.CountedOf(ofTheStack, stackName, onlyStack);
                        return new Judged(linked, result, CaseResultRules.OutcomeOf(result, cutOff), ofTheStack);
                    })
                    .ToList();
            });
    }

    /// <summary>Per subject, the ids its own links and its tasks' name, each once; one can outlive its case.</summary>
    private async Task<ILookup<Guid, Guid>> LinksAsync(
        IReadOnlyList<Subject> subjects, CancellationToken cancellationToken)
    {
        var subjectOf = subjects
            .SelectMany(subject => subject.Tasks.Append(subject.Issue).Select(issue => (issue.Id, Subject: subject.Issue.Id)))
            .ToDictionary(pair => pair.Id, pair => pair.Subject);
        var issueIds = subjectOf.Keys.ToList();
        var links = await db.Set<VerificationLinkRow>().AsNoTracking()
            .Where(link => link.TargetType == VerificationLinkRow.TestCase && issueIds.Contains(link.IssueId))
            .Select(link => new { link.IssueId, link.TargetId })
            .ToListAsync(cancellationToken);
        return links
            .Select(link => (Subject: subjectOf[link.IssueId], CaseId: link.TargetId))
            .Distinct()
            .ToLookup(pair => pair.Subject, pair => pair.CaseId);
    }

    private async Task<ILookup<Guid, Guid>> WaitingSuggestionsAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var rows = await db.Set<SuggestionRow>().AsNoTracking()
            .Where(row => row.Status == SuggestionRow.Pending && issueIds.Contains(row.IssueId))
            .Select(row => new { row.IssueId, row.CaseId })
            .ToListAsync(cancellationToken);
        return rows.ToLookup(row => row.IssueId, row => row.CaseId);
    }

    private async Task<IReadOnlyDictionary<Guid, int>> PendingProposalsAsync(
        IReadOnlyCollection<Guid> issueIds, CancellationToken cancellationToken)
    {
        var wanted = issueIds.ToArray();
        var rows = await db.Database.SqlQuery<ProposalCountRow>(
            $"""
            SELECT p.issue_id AS "IssueId", count(*)::int AS "Waiting"
              FROM ai_proposal p
             WHERE p.issue_id = ANY({wanted})
               AND p.status = 'PENDING'
             GROUP BY p.issue_id
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.IssueId, row => row.Waiting);
    }

    private async Task<IReadOnlyDictionary<Guid, LinkedCaseRow>> LiveCasesAsync(
        Guid projectId, IEnumerable<Guid> caseIds, CancellationToken cancellationToken)
    {
        var wanted = caseIds.Distinct().ToArray();
        if (wanted.Length == 0)
        {
            return new Dictionary<Guid, LinkedCaseRow>();
        }

        var rows = await db.Database.SqlQuery<LinkedCaseRow>(
            $"""
            SELECT c.id AS "Id", c.key AS "Key", c.title AS "Title", c.lifecycle_status AS "LifecycleStatus",
                   c.estimated_duration_sec AS "EstimatedDurationSec"
              FROM test_case c
             WHERE c.project_id = {projectId}
               AND c.id = ANY({wanted})
               AND c.deleted_at IS NULL
            """).ToListAsync(cancellationToken);
        return rows.ToDictionary(row => row.Id);
    }

    /// <summary>
    /// The newest recorded execution of each case against the release's version, per stack its runs name and per person who
    /// recorded one, so the newest of them is the case's result and their people are who ran it.
    /// </summary>
    private async Task<ILookup<Guid, CaseExecution>> ExecutionsAsync(
        ReleaseRow release, Guid[] caseIds, CancellationToken cancellationToken)
    {
        if (caseIds.Length == 0)
        {
            return Array.Empty<CaseExecution>().ToLookup(row => row.CaseId);
        }

        var rows = await db.Database.SqlQuery<CaseExecution>(
            $"""
            SELECT DISTINCT ON (e.case_id, lower(r.release_stack), e.executed_by)
                   e.case_id AS "CaseId", e.id AS "ExecutionId", r.release_stack AS "RunStack", s.kind AS "StatusKind",
                   e.executed_at AS "ExecutedAt", r.id AS "RunId", r.key AS "RunKey", e.executed_by AS "ExecutedBy",
                   r.build_number AS "Build"
              FROM test_execution e
              JOIN test_run r ON r.id = e.run_id
              LEFT JOIN case_status s ON s.id = e.status_id
             WHERE e.case_id = ANY({caseIds})
               AND e.release_version = {release.Version}
               AND e.executed_at IS NOT NULL
               AND r.project_id = {release.ProjectId}
               AND r.deleted_at IS NULL
             ORDER BY e.case_id, lower(r.release_stack), e.executed_by, e.executed_at DESC, e.id DESC
            """).ToListAsync(cancellationToken);
        return rows.ToLookup(row => row.CaseId);
    }

    private async Task<bool> IsOnlyStackAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        await db.Set<ReleaseRow>()
            .CountAsync(
                other => other.ProjectId == release.ProjectId && other.Version == release.Version, cancellationToken) == 1;

    private async Task<ILookup<Guid, DateTime>> VerdictMovesAsync(Guid releaseId, CancellationToken cancellationToken)
    {
        var moves = await db.Set<ReleaseCheckRow>().AsNoTracking()
            .Where(check => check.ReleaseId == releaseId && check.IssueId != null && check.MovedAt != null)
            .Select(check => new { check.IssueId, check.MovedAt })
            .ToListAsync(cancellationToken);
        return moves.ToLookup(move => move.IssueId.GetValueOrDefault(), move => move.MovedAt.GetValueOrDefault());
    }

    /// <summary>The newest unfinished run of the release's version and stack that holds every one of the cases.</summary>
    private async Task<OpenRun?> OpenRunAsync(
        ReleaseRow release, string stackName, IEnumerable<Guid> caseIds, CancellationToken cancellationToken)
    {
        var wanted = caseIds.ToArray();
        var runs = await UnfinishedRunsAsync(release, stackName, wanted, cancellationToken);
        return CaseResultRules.HoldingAll(runs, wanted) is { } open ? new OpenRun(open.RunId, open.RunKey) : null;
    }

    /// <summary>One issue whose cases are wanted, with the tasks listed under it.</summary>
    internal sealed record Subject(IssueRow Issue, IReadOnlyList<IssueRow> Tasks);

    /// <param name="OfTheStack">The case's executions of the release's version and stack, at least one per person who ran it.</param>
    internal sealed record Judged(
        LinkedCaseRow Case, CaseExecution? Result, ReleaseCaseOutcome Outcome, IReadOnlyList<CaseExecution> OfTheStack);

    internal sealed record LinkedCaseRow(Guid Id, string Key, string Title, string LifecycleStatus, int? EstimatedDurationSec);

    private sealed record ProposalCountRow(Guid IssueId, int Waiting);

    private sealed record OpenRunRow(Guid RunId, string RunKey, string? RunStack, Guid CaseId);
}
