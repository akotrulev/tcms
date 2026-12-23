using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using RunbookRevisionRow = Tcms.Tracker.Persistence.RunbookRevision;
using RunbookRevisionView = Tcms.Http.Contract.RunbookRevision;
using RunbookRow = Tcms.Tracker.Persistence.Runbook;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;
using RunbookTestView = Tcms.Http.Contract.RunbookTest;
using RunbookView = Tcms.Http.Contract.Runbook;

namespace Tcms.Tracker.Releases.Runbooks;

/// <summary>
/// Runbooks as they are read (plan 045). Ungated: the caller has passed the project gate. A carry of a deleted issue and the
/// key of a deleted test case are left out of a read, so saving what was read does not send a key the project no longer has.
/// </summary>
internal sealed class RunbookReader(TcmsDbContext db, ReleaseFacts facts, IPeopleDirectory people, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>One entry per area with a runbook, in the areas' order, "No area" last. A retired area's is left out.</summary>
    /// <param name="areas">The project's live areas, in their list's order.</param>
    public async Task<IReadOnlyList<RunbookSummary>> ListAsync(
        Guid projectId, IReadOnlyList<IssueSortingValue> areas, CancellationToken cancellationToken)
    {
        var runbooks = await db.Set<RunbookRow>().AsNoTracking()
            .Where(runbook => runbook.ProjectId == projectId)
            .Select(runbook => new
            {
                runbook.AreaId,
                Tests = db.Set<RunbookTestRow>().Count(test => test.RunbookId == runbook.Id && test.RetiredAt == null),
            })
            .ToListAsync(cancellationToken);
        var byArea = runbooks.ToDictionary(runbook => runbook.AreaId ?? Guid.Empty, runbook => runbook.Tests);
        var lastRuns = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => run.ProjectId == projectId)
            .GroupBy(run => run.AreaId)
            .Select(group => new { AreaId = group.Key, At = group.Max(run => run.StartedAt) })
            .ToListAsync(cancellationToken);
        var lastRunAt = lastRuns.ToDictionary(run => run.AreaId ?? Guid.Empty, run => Instant.Of(run.At));
        return areas.Select(area => (Id: (Guid?)area.Id, Name: (string?)area.Name))
            .Append((Id: null, Name: null))
            .Where(area => byArea.ContainsKey(area.Id ?? Guid.Empty))
            .Select(area => new RunbookSummary(
                area.Id,
                area.Name,
                lastRunAt.TryGetValue(area.Id ?? Guid.Empty, out var at) ? at : null,
                byArea[area.Id ?? Guid.Empty]))
            .ToList();
    }

    /// <summary>The area's notes and tests, retired ones included, by number; an empty one for an area with none.</summary>
    /// <param name="userId">The caller, whose own last run says which tests changed.</param>
    public async Task<RunbookView> ReadAsync(
        Guid userId, Guid projectId, Guid? areaId, string? areaName, CancellationToken cancellationToken)
    {
        if (await FindAsync(projectId, areaId, cancellationToken) is not { } runbook)
        {
            return new RunbookView(areaId, areaName, notes: null, tests: []);
        }

        var notes = await RevisionAsync(runbook.NotesRevisionId, cancellationToken);
        var tests = await db.Set<RunbookTestRow>().AsNoTracking()
            .Where(test => test.RunbookId == runbook.Id)
            .OrderBy(test => test.Number)
            .ToListAsync(cancellationToken);
        var texts = await TextsAsync(tests, cancellationToken);
        var everyone = await AuthorsAsync(notes is null ? texts.Values : texts.Values.Append(notes), cancellationToken);
        var keys = await IssueKeysAsync(texts.Values, cancellationToken);
        var cases = await facts.LiveCaseKeysAsync(
            projectId,
            texts.Values.SelectMany(text => RevisionColumns.CaseKeys(text.CaseKeys)).ToHashSet(StringComparer.Ordinal),
            cancellationToken);
        var liveCases = cases.ToHashSet(StringComparer.Ordinal);
        var yourLastRun = await LastRunAsync(userId, projectId, areaId, cancellationToken);
        var outcomes = await LastOutcomesAsync(tests.Select(test => test.Id).ToList(), cancellationToken);
        return new RunbookView(
            areaId,
            areaName,
            notes is null ? null : NotesView(notes, everyone),
            tests.Select(test => TestView(
                    test, texts[test.RevisionId], keys, liveCases, everyone, yourLastRun, outcomes.GetValueOrDefault(test.Id)))
                .ToList());
    }

    /// <summary>Newest first: the notes', or one test's. Null for a test that is not of this area's runbook.</summary>
    public async Task<IReadOnlyList<RunbookRevisionView>?> RevisionsAsync(
        Guid projectId, Guid? areaId, Guid? testId, CancellationToken cancellationToken)
    {
        var runbook = await FindAsync(projectId, areaId, cancellationToken);
        if (runbook is null)
        {
            return testId is null ? [] : null;
        }

        if (testId is not null
            && !await db.Set<RunbookTestRow>()
                .AnyAsync(test => test.Id == testId && test.RunbookId == runbook.Id, cancellationToken))
        {
            return null;
        }

        var revisions = await db.Set<RunbookRevisionRow>().AsNoTracking()
            .Where(revision => revision.RunbookId == runbook.Id && revision.TestId == testId)
            .OrderByDescending(revision => revision.Id)
            .ToListAsync(cancellationToken);
        var everyone = await AuthorsAsync(revisions, cancellationToken);
        var keys = await IssueKeysAsync(revisions, cancellationToken);
        return revisions
            .Select(revision => new RunbookRevisionView(
                revision.Body,
                revision.ByToken,
                CarriesOf(revision, keys),
                revision.Id,
                revision.Title,
                Instant.Of(revision.CreatedAt),
                everyone[revision.CreatedBy]))
            .ToList();
    }

    /// <summary>
    /// The area's runbook as a writer of sheets is told it: the notes and the tests that run for this stack, the retired left
    /// out. Null when the area has no runbook.
    /// </summary>
    public async Task<RunbookExcerpt?> ExcerptAsync(
        Guid projectId, Guid? areaId, Guid stackId, CancellationToken cancellationToken)
    {
        if (await FindAsync(projectId, areaId, cancellationToken) is not { } runbook)
        {
            return null;
        }

        var notes = await RevisionAsync(runbook.NotesRevisionId, cancellationToken);
        var tests = await LiveTestsOfAsync(runbook.Id, stackId, cancellationToken);
        return new RunbookExcerpt(
            notes?.Body,
            tests.Select(test => new RunbookExcerptTest(test.Body, test.Carries, test.Key, test.Title)).ToList());
    }

    /// <summary>
    /// The tests of the area's runbook that a run of the stack takes, by number: the retired and other stacks' left out. None
    /// when the area has no runbook.
    /// </summary>
    public async Task<IReadOnlyList<LiveRunbookTest>> LiveTestsAsync(
        Guid projectId, Guid? areaId, Guid stackId, CancellationToken cancellationToken) =>
        await FindAsync(projectId, areaId, cancellationToken) is { } runbook
            ? await LiveTestsOfAsync(runbook.Id, stackId, cancellationToken)
            : [];

    /// <summary>The notes as just saved.</summary>
    public async Task<RunbookNotes> SavedNotesAsync(RunbookRevisionRow revision, CancellationToken cancellationToken) =>
        NotesView(revision, await AuthorsAsync([revision], cancellationToken));

    /// <summary>The test as just saved, its case keys checked by the save.</summary>
    public async Task<RunbookTestView> SavedTestAsync(
        Guid userId,
        Guid projectId,
        Guid? areaId,
        RunbookTestRow test,
        RunbookRevisionRow revision,
        CancellationToken cancellationToken) =>
        TestView(
            test,
            revision,
            await IssueKeysAsync([revision], cancellationToken),
            RevisionColumns.CaseKeys(revision.CaseKeys).ToHashSet(StringComparer.Ordinal),
            await AuthorsAsync([revision], cancellationToken),
            await LastRunAsync(userId, projectId, areaId, cancellationToken),
            (await LastOutcomesAsync([test.Id], cancellationToken)).GetValueOrDefault(test.Id));

    internal static RunbookNotes NotesView(RunbookRevisionRow revision, IReadOnlyDictionary<Guid, UserRef> everyone) =>
        new(revision.Body, revision.ByToken, revision.Id, Instant.Of(revision.CreatedAt), everyone[revision.CreatedBy]);

    internal static RunbookTestView TestView(
        RunbookTestRow test,
        RunbookRevisionRow text,
        IReadOnlyDictionary<Guid, string> issueKeys,
        IReadOnlySet<string> liveCaseKeys,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        DateTime? yourLastRun,
        string? lastOutcome) =>
        new(
            body: text.Body,
            byAssistant: text.ByToken,
            carries: CarriesOf(text, issueKeys),
            caseKeys: RevisionColumns.CaseKeys(text.CaseKeys).Where(liveCaseKeys.Contains).ToList(),
            changedSinceYourRun: yourLastRun is not { } ran || text.CreatedAt > ran,
            everyRun: test.EveryRun,
            id: test.Id,
            key: test.Key,
            lastResult: lastOutcome is null ? null : Enum.Parse<RunResultOutcome>(lastOutcome),
            retired: test.RetiredAt is not null,
            revisionId: text.Id,
            stackId: test.StackId,
            title: text.Title!,
            writtenAt: Instant.Of(text.CreatedAt),
            writtenBy: everyone[text.CreatedBy]);

    /// <summary>In the order saved, each issue under the key it has now.</summary>
    internal static IReadOnlyList<CarriedCheck> CarriesOf(
        RunbookRevisionRow revision, IReadOnlyDictionary<Guid, string> issueKeys) =>
        RevisionColumns.Carries(revision.Carries)
            .Where(carry => issueKeys.ContainsKey(carry.IssueId))
            .Select(carry => new CarriedCheck(carry.CheckId, carry.CheckText, issueKeys[carry.IssueId]))
            .ToList();

    /// <summary>When the caller last started a run of the area, whatever became of it; null when they never did.</summary>
    private Task<DateTime?> LastRunAsync(Guid userId, Guid projectId, Guid? areaId, CancellationToken cancellationToken) =>
        db.Set<RunbookRunRow>()
            .Where(run => run.ProjectId == projectId && run.AreaId == areaId && run.StartedBy == userId)
            .MaxAsync(run => (DateTime?)run.StartedAt, cancellationToken);

    /// <summary>The latest outcome of each test that was ever reported, whoever ran it.</summary>
    private async Task<IReadOnlyDictionary<Guid, string>> LastOutcomesAsync(
        IReadOnlyCollection<Guid> testIds, CancellationToken cancellationToken) =>
        await db.Set<RunbookTestRow>()
            .Where(test => testIds.Contains(test.Id))
            .Select(test => new
            {
                test.Id,
                Outcome = db.Set<RunbookRunResultRow>()
                    .Where(result => result.TestId == test.Id)
                    .OrderByDescending(result => result.RecordedAt).ThenByDescending(result => result.Id)
                    .Select(result => result.Outcome)
                    .FirstOrDefault(),
            })
            .Where(test => test.Outcome != null)
            .ToDictionaryAsync(test => test.Id, test => test.Outcome!, cancellationToken);

    private async Task<IReadOnlyList<LiveRunbookTest>> LiveTestsOfAsync(
        Guid runbookId, Guid stackId, CancellationToken cancellationToken)
    {
        var tests = await db.Set<RunbookTestRow>().AsNoTracking()
            .Where(test => test.RunbookId == runbookId && test.RetiredAt == null
                && (test.StackId == null || test.StackId == stackId))
            .OrderBy(test => test.Number)
            .ToListAsync(cancellationToken);
        var texts = await TextsAsync(tests, cancellationToken);
        var keys = await IssueKeysAsync(texts.Values, cancellationToken);
        return tests
            .Select(test =>
            {
                var text = texts[test.RevisionId];
                return new LiveRunbookTest(test.Id, test.Key, text.Title!, text.Body, CarriesOf(text, keys));
            })
            .ToList();
    }

    private Task<RunbookRow?> FindAsync(Guid projectId, Guid? areaId, CancellationToken cancellationToken) =>
        db.Set<RunbookRow>().AsNoTracking()
            .SingleOrDefaultAsync(runbook => runbook.ProjectId == projectId && runbook.AreaId == areaId, cancellationToken);

    private async Task<RunbookRevisionRow?> RevisionAsync(Guid? id, CancellationToken cancellationToken) =>
        id is null
            ? null
            : await db.Set<RunbookRevisionRow>().AsNoTracking()
                .SingleAsync(revision => revision.Id == id, cancellationToken);

    /// <summary>Each test's current text, by revision id.</summary>
    private async Task<IReadOnlyDictionary<Guid, RunbookRevisionRow>> TextsAsync(
        IReadOnlyCollection<RunbookTestRow> tests, CancellationToken cancellationToken)
    {
        var ids = tests.Select(test => test.RevisionId).ToList();
        return await db.Set<RunbookRevisionRow>().AsNoTracking()
            .Where(revision => ids.Contains(revision.Id))
            .ToDictionaryAsync(revision => revision.Id, cancellationToken);
    }

    private Task<IReadOnlyDictionary<Guid, UserRef>> AuthorsAsync(
        IEnumerable<RunbookRevisionRow> revisions, CancellationToken cancellationToken) =>
        people.ResolveAsync(CompanyId, revisions.Select(revision => revision.CreatedBy).ToHashSet(), cancellationToken);

    /// <summary>The key of every live issue the texts carry, by id.</summary>
    internal async Task<IReadOnlyDictionary<Guid, string>> IssueKeysAsync(
        IEnumerable<RunbookRevisionRow> revisions, CancellationToken cancellationToken)
    {
        var ids = revisions.SelectMany(revision => RevisionColumns.Carries(revision.Carries))
            .Select(carry => carry.IssueId)
            .Distinct()
            .ToList();
        return await db.LiveIssues().AsNoTracking()
            .Where(issue => ids.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, issue => issue.IssueKey, cancellationToken);
    }
}
