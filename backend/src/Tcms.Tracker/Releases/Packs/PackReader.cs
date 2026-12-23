using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Releases.Runbooks;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRunIssueRow = Tcms.Tracker.Persistence.RunbookRunIssue;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// A part of a cut release with its sheet (plan 044). Which issues the part holds and in what order is the release page's
/// answer (<see cref="ReleaseContentsReader"/>). Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class PackReader(
    TcmsDbContext db,
    ReleaseContentsReader contents,
    PackMaterialReader materials,
    RunbookReader runbooks,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Null for a part the release does not have, or an area with no issues in it.</summary>
    public async Task<PackPart?> PartAsync(ReleaseRow release, Guid? areaId, int part, CancellationToken cancellationToken) =>
        PackPart.Of(await contents.ReadAsync(release, cancellationToken), areaId, part);

    /// <summary>One issue the release lists, as the release page reads it.</summary>
    public async Task<ReleaseIssue> ReadListedAsync(ReleaseRow release, string key, CancellationToken cancellationToken) =>
        (await contents.ReadAsync(release, cancellationToken)).Issues.Single(issue => issue.Key == key);

    public async Task<ReleasePack> PackAsync(ReleaseRow release, PackPart part, CancellationToken cancellationToken)
    {
        var issues = await IssuesAsync(release, part.Issues, cancellationToken);
        var areaId = part.Area.AreaId;
        var number = part.Area.Part;
        var note = await db.Set<ReleaseAreaRow>().AsNoTracking()
            .Where(area => area.ReleaseId == release.Id && area.AreaId == areaId && area.Part == number)
            .Select(area => area.Note)
            .SingleOrDefaultAsync(cancellationToken);
        return new ReleasePack(
            areaId: areaId,
            areaName: part.AreaName,
            evidenceOnly: PackRules.ClosedByEvidence(issues),
            issues: issues,
            note: note,
            owner: part.Area.Owner,
            part: number,
            parts: part.Parts,
            releaseId: release.Id,
            stackName: part.Contents.StackName,
            testState: part.Area.TestState,
            version: release.Version);
    }

    /// <summary>How many tests the part's area has for the release's stack, and the last finished run of the part.</summary>
    public async Task<RunbookSoFar> SoFarAsync(ReleaseRow release, PackPart part, CancellationToken cancellationToken)
    {
        var areaId = part.Area.AreaId;
        var number = part.Area.Part;
        var tests = await runbooks.LiveTestsAsync(release.ProjectId, areaId, release.StackId, cancellationToken);
        var last = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => run.ReleaseId == release.Id && run.AreaId == areaId && run.Part == number
                && run.Status == nameof(RunbookRunStatus.FINISHED))
            .OrderByDescending(run => run.Number)
            .Select(run => new { run.Id, run.Number })
            .FirstOrDefaultAsync(cancellationToken);
        if (last is null)
        {
            return new RunbookSoFar(tests.Count, null);
        }

        var outcomes = await db.Set<RunbookRunIssueRow>().AsNoTracking()
            .Where(row => row.RunId == last.Id)
            .Select(row => row.Result)
            .ToListAsync(cancellationToken);
        return new RunbookSoFar(tests.Count, new LastRun(last.Number, outcomes.Select(Enum.Parse<RunIssueResult>).ToList()));
    }

    /// <summary>Each of the listed issues with its entry and the entry's checks, in the order given.</summary>
    public async Task<IReadOnlyList<PackIssue>> IssuesAsync(
        ReleaseRow release, IReadOnlyList<ReleaseIssue> listed, CancellationToken cancellationToken)
    {
        var rows = await db.PackIssueRowsAsync(release, listed, cancellationToken);
        var entries = await db.PackEntriesAsync(release.Id, rows.Values, cancellationToken);
        var sources = await materials.SourcesAsync(
            rows.Values.Where(issue => entries.ContainsKey(issue.Id)).ToList(), cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId,
            entries.Values.SelectMany(entry => new[] { (Guid?)entry.WrittenById, entry.EditedById })
                .OfType<Guid>()
                .ToHashSet(),
            cancellationToken);
        var lines = listed.ToDictionary(
            issue => issue.Key,
            issue => entries.GetValueOrDefault(rows[issue.Key].Id) is { } written ? CheckLines.Read(written.Body) : [],
            StringComparer.Ordinal);
        var tests = await TestsAsync(
            release, listed.Where(issue => lines[issue.Key].Count > 0).Select(issue => issue.AreaId), cancellationToken);
        var latest = await LatestResultsAsync(
            release.Id, tests.SelectMany(area => area).Select(test => test.Id).ToList(), cancellationToken);
        return listed
            .Select(issue =>
            {
                var row = rows[issue.Key];
                return new PackIssue(
                    checks: PackRules.ChecksOf(
                        lines[issue.Key],
                        issue.Tasks.Select(task => task.Key).Append(issue.Key).ToHashSet(StringComparer.Ordinal),
                        [.. tests[issue.AreaId ?? Guid.Empty]],
                        latest),
                    entry: entries.GetValueOrDefault(row.Id) is { } entry
                        ? EntryOf(entry, row.StatusEnteredAt, issue.TestState, sources[row.Id].Version(), everyone)
                        : null,
                    failed: PackRules.FailedOf(issue.TestState, issue.Verdict),
                    key: issue.Key,
                    mustTest: PackRules.MustTest(issue),
                    needs: issue.Needs,
                    run: issue.Run,
                    testState: issue.TestState,
                    title: issue.Title);
            })
            .ToList();
    }

    /// <summary>The tests of each area's runbook, by area id with "No area" under the empty one; one read an area.</summary>
    private async Task<ILookup<Guid, LiveRunbookTest>> TestsAsync(
        ReleaseRow release, IEnumerable<Guid?> areaIds, CancellationToken cancellationToken)
    {
        var found = new List<(Guid Area, LiveRunbookTest Test)>();
        foreach (var areaId in areaIds.Distinct())
        {
            var tests = await runbooks.LiveTestsAsync(release.ProjectId, areaId, release.StackId, cancellationToken);
            found.AddRange(tests.Select(test => (areaId ?? Guid.Empty, test)));
        }

        return found.ToLookup(each => each.Area, each => each.Test);
    }

    /// <summary>Each test's newest result in the release, whichever run reported it, by test.</summary>
    private async Task<IReadOnlyDictionary<Guid, LatestTestResult>> LatestResultsAsync(
        Guid releaseId, IReadOnlyCollection<Guid> testIds, CancellationToken cancellationToken)
    {
        if (testIds.Count == 0)
        {
            return new Dictionary<Guid, LatestTestResult>();
        }

        var results = await db.Set<RunbookRunResultRow>().AsNoTracking()
            .Where(result => testIds.Contains(result.TestId))
            .Join(
                db.Set<RunbookRunRow>().Where(run => run.ReleaseId == releaseId),
                result => result.RunId,
                run => run.Id,
                (result, run) => new { result.Id, result.TestId, result.Outcome, result.RecordedAt, RunId = run.Id, run.Number })
            .ToListAsync(cancellationToken);
        return results
            .GroupBy(result => result.TestId)
            .ToDictionary(
                test => test.Key,
                test => test.OrderByDescending(result => result.RecordedAt).ThenByDescending(result => result.Id)
                    .Select(result => new LatestTestResult(
                        Enum.Parse<RunResultOutcome>(result.Outcome), result.RunId, result.Number))
                    .First());
    }

    /// <summary>One entry on the wire.</summary>
    /// <param name="materialVersion">The version of the issue's material as it is now.</param>
    internal static PackEntry EntryOf(
        ReleasePackEntryRow entry,
        DateTime statusEnteredAt,
        IssueTestState testState,
        string materialVersion,
        IReadOnlyDictionary<Guid, UserRef> everyone) =>
        new(
            beforeFix: PackRules.BeforeFix(testState, entry.WrittenAt, statusEnteredAt),
            body: entry.Body,
            changedSince: !string.Equals(entry.MaterialVersion, materialVersion, StringComparison.Ordinal),
            editedBy: entry.EditedById is { } editor ? everyone.GetValueOrDefault(editor) : null,
            evidenceOnly: entry.EvidenceOnly,
            held: entry.EditedById is not null,
            lockVersion: entry.LockVersion,
            noScreen: entry.NoScreen,
            questions: QuestionsColumn.Parse(entry.Questions),
            redraftRequested: entry.RedraftRequestedAt is not null,
            writtenAt: Instant.Of(entry.WrittenAt),
            writtenBy: everyone[entry.WrittenById]);
}
