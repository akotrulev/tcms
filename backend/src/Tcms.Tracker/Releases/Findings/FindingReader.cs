using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Issues;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using FindingNoteView = Tcms.Http.Contract.FindingNote;
using FindingView = Tcms.Http.Contract.Finding;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using IssueTypeRow = Tcms.Tracker.Persistence.IssueType;
using ReleaseFindingNoteRow = Tcms.Tracker.Persistence.ReleaseFindingNote;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using RunbookRunRow = Tcms.Tracker.Persistence.RunbookRun;
using RunbookTestRow = Tcms.Tracker.Persistence.RunbookTest;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases.Findings;

/// <summary>Findings as they are read (plan 046). Ungated: the caller has passed the project gate.</summary>
internal sealed class FindingReader(
    TcmsDbContext db,
    FindingFiles findingFiles,
    IssueFiles files,
    IProjectClassification classification,
    IPeopleDirectory people,
    ICompanyContext companyContext)
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>The page asked for: a release's findings by number, else newest first; or the filters at fault.</summary>
    public async Task<FindingAnswer> ListAsync(
        Guid projectId, FindingListFilter filter, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var status = Named<FindingStatus>(errors, "status", filter.Status);
        var kind = Named<FindingKind>(errors, "kind", filter.Kind);
        if (!errors.IsEmpty)
        {
            return new FindingAnswer.Invalid(errors.ToDictionary());
        }

        var areas = await AreasAsync(projectId, cancellationToken);
        var rows = Filtered(projectId, filter, status, kind, areas.Keys);
        var (page, size) = PageOf(filter.Page, filter.Size);
        var ordered = filter.ReleaseId is null
            ? rows.OrderByDescending(finding => finding.CreatedAt).ThenByDescending(finding => finding.Id)
            : rows.OrderBy(finding => finding.Number).ThenBy(finding => finding.Id);
        var shown = await ordered
            .Skip((int)Math.Min((long)page * size, int.MaxValue))
            .Take(size)
            .ToListAsync(cancellationToken);
        var total = await rows.CountAsync(cancellationToken);
        var context = await ContextAsync(shown, areas, [], cancellationToken);
        return new FindingAnswer.Listed(
            new FindingSummaryPage(shown.Select(finding => SummaryOf(finding, context)).ToList(), page, size, total));
    }

    public async Task<FindingView> ReadAsync(ReleaseFindingRow finding, CancellationToken cancellationToken)
    {
        var notes = await db.Set<ReleaseFindingNoteRow>().AsNoTracking()
            .Where(note => note.FindingId == finding.Id)
            .OrderBy(note => note.CreatedAt).ThenBy(note => note.Id)
            .ToListAsync(cancellationToken);
        var areas = await AreasAsync(finding.ProjectId, cancellationToken);
        var everyone = new[] { finding.CreatedBy, finding.VerifiedBy, finding.RuledBy, finding.ClosedBy }
            .OfType<Guid>()
            .Concat(notes.Select(note => note.CreatedBy));
        var context = await ContextAsync([finding], areas, everyone, cancellationToken);
        var summary = SummaryOf(finding, context);
        var release = context.Releases[finding.ReleaseId];
        var attachments = await files.ViewsAsync(
            [.. context.Files[finding.Id]], file => FindingFiles.Url(finding.ReleaseId, finding.Id, file.Id),
            cancellationToken);
        return new FindingView(
            account: finding.Account,
            actual: finding.Actual,
            areaId: summary.AreaId,
            areaName: summary.AreaName,
            attachments: attachments,
            build: finding.Build,
            byAssistant: summary.ByAssistant,
            closedAt: Instant.Of(finding.ClosedAt),
            closedBy: Person(context, finding.ClosedBy),
            closeNote: finding.CloseNote,
            closeReason: summary.CloseReason,
            createdAt: summary.CreatedAt,
            createdBy: context.People[finding.CreatedBy],
            decidedBy: finding.DecidedBy,
            duplicateOf: await MarkOfAsync(finding.DuplicateOfId, cancellationToken),
            environment: finding.Environment,
            expected: finding.Expected,
            foundInKey: summary.FoundInKey,
            id: finding.Id,
            issueKey: summary.IssueKey,
            kind: summary.Kind,
            missing: summary.Missing,
            noFileReason: finding.NoFileReason,
            notes: await NotesAsync(notes, context.People, cancellationToken),
            number: finding.Number,
            outcome: summary.Outcome,
            owner: summary.Owner,
            releaseId: finding.ReleaseId,
            returnable: await IsReturnableAsync(
                release, finding.FoundInIssueId is { } found ? context.Issues.GetValueOrDefault(found) : null,
                cancellationToken),
            rowVersion: finding.RowVersion,
            ruledAt: Instant.Of(finding.RuledAt),
            ruledBy: Person(context, finding.RuledBy),
            runId: finding.RunId,
            runNumber: summary.RunNumber,
            sameAsKey: KeyOf(context, finding.SameAsIssueId),
            severity: summary.Severity,
            stackId: finding.StackId,
            stackName: summary.StackName,
            status: summary.Status,
            steps: finding.Steps,
            stillFails: finding.StillFails,
            testId: finding.TestId,
            testKey: await TestKeyAsync(finding.TestId, cancellationToken),
            title: finding.Title,
            verifiedAt: Instant.Of(finding.VerifiedAt),
            verifiedBy: Person(context, finding.VerifiedBy),
            version: summary.Version);
    }

    /// <summary>A finding by its id, for a read that has passed its own gate on the issue it names.</summary>
    public async Task<FindingView> ReadAsync(Guid findingId, CancellationToken cancellationToken) =>
        await ReadAsync(
            await db.Set<ReleaseFindingRow>().AsNoTracking()
                .SingleAsync(finding => finding.Id == findingId, cancellationToken),
            cancellationToken);

    /// <summary>The findings found in an issue and those logged to it, newest first.</summary>
    public async Task<(IReadOnlyList<FindingSummary> FoundIn, IReadOnlyList<FindingSummary> LoggedTo)> OfIssueAsync(
        Guid projectId, Guid issueId, CancellationToken cancellationToken)
    {
        var rows = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .Where(finding => finding.ProjectId == projectId
                && (finding.FoundInIssueId == issueId || finding.IssueId == issueId))
            .OrderByDescending(finding => finding.CreatedAt).ThenByDescending(finding => finding.Id)
            .ToListAsync(cancellationToken);
        var shown = await SummariesAsync(projectId, rows, cancellationToken);
        var placed = rows.Zip(shown).ToList();
        return (
            [.. placed.Where(pair => pair.First.FoundInIssueId == issueId).Select(pair => pair.Second)],
            [.. placed.Where(pair => pair.First.IssueId == issueId).Select(pair => pair.Second)]);
    }

    /// <summary>Findings of one project as rows of a list, in the order given, read once for all of them.</summary>
    public async Task<IReadOnlyList<FindingSummary>> SummariesAsync(
        Guid projectId, IReadOnlyList<ReleaseFindingRow> findings, CancellationToken cancellationToken)
    {
        if (findings.Count == 0)
        {
            return [];
        }

        var context = await ContextAsync(findings, await AreasAsync(projectId, cancellationToken), [], cancellationToken);
        return findings.Select(finding => SummaryOf(finding, context)).ToList();
    }

    /// <summary>Whether "still fails" is offered: <see cref="FindingRules.IsReturnable"/> over what stands now.</summary>
    /// <param name="foundIn">The finding's found-in issue, or null.</param>
    public async Task<bool> IsReturnableAsync(ReleaseRow release, IssueRow? foundIn, CancellationToken cancellationToken)
    {
        if (foundIn is null)
        {
            return false;
        }

        var listed = await ReleaseIssues.ReadAsync(db, release, cancellationToken);
        var isDefect = await db.Set<IssueTypeRow>()
            .AnyAsync(type => type.Id == foundIn.TypeId && type.IsDefect, cancellationToken);
        return FindingRules.IsReturnable(
            Enum.Parse<ReleaseStatus>(release.Status), listed.Listed.Any(issue => issue.Id == foundIn.Id), isDefect);
    }

    /// <summary>One note as the wire has it.</summary>
    public async Task<FindingNoteView> NoteAsync(ReleaseFindingNoteRow note, CancellationToken cancellationToken)
    {
        var everyone = await people.ResolveAsync(CompanyId, new HashSet<Guid> { note.CreatedBy }, cancellationToken);
        return (await NotesAsync([note], everyone, cancellationToken))[0];
    }

    /// <summary>A negative page reads as the first and a non-positive size as the default; a size past the maximum is capped.</summary>
    internal static (int Page, int Size) PageOf(int? page, int? size) =>
        (Math.Max(page ?? 0, 0), size is { } wanted && wanted > 0 ? Math.Min(wanted, MaxPageSize) : DefaultPageSize);

    /// <summary>The found-in issue's area, else the run's; a retired one is no area.</summary>
    internal static Guid? AreaOf(Guid? foundInArea, Guid? runArea, IReadOnlyDictionary<Guid, string> live) =>
        foundInArea is { } found && live.ContainsKey(found) ? found
        : runArea is { } run && live.ContainsKey(run) ? run
        : null;

    /// <summary>A filter's value by its wire name, or null when it was not sent.</summary>
    internal static TEnum? Named<TEnum>(FieldErrors errors, string field, string? sent)
        where TEnum : struct, Enum
    {
        if (sent is null)
        {
            return null;
        }

        if (Enum.GetNames<TEnum>().Contains(sent, StringComparer.Ordinal))
        {
            return Enum.Parse<TEnum>(sent);
        }

        errors.Add(field, $"Send one of: {string.Join(", ", Enum.GetNames<TEnum>())}.");
        return null;
    }

    private IQueryable<ReleaseFindingRow> Filtered(
        Guid projectId,
        FindingListFilter filter,
        FindingStatus? status,
        FindingKind? kind,
        IEnumerable<Guid> liveAreas)
    {
        var rows = db.Set<ReleaseFindingRow>().AsNoTracking().Where(finding => finding.ProjectId == projectId);
        if (filter.ReleaseId is { } release)
        {
            rows = rows.Where(finding => finding.ReleaseId == release);
        }

        if (status?.ToString() is { } inStatus)
        {
            rows = rows.Where(finding => finding.Status == inStatus);
        }

        if (kind?.ToString() is { } ofKind)
        {
            rows = rows.Where(finding => finding.Kind == ofKind);
        }

        if (filter.OwnerId is { } owner)
        {
            rows = rows.Where(finding => finding.OwnerId == owner);
        }

        if (filter.Unowned == true)
        {
            rows = rows.Where(finding => finding.OwnerId == null);
        }

        if (filter.StackId is { } stack)
        {
            rows = rows.Where(finding => finding.StackId == stack);
        }

        if (filter.IssueKey is { } key)
        {
            rows = rows.Where(finding =>
                db.LiveIssues().Any(issue => issue.Id == finding.FoundInIssueId && issue.IssueKey == key));
        }

        return filter.AreaId is null && filter.NoArea != true ? rows : InArea(rows, filter, liveAreas);
    }

    /// <summary><see cref="AreaOf"/> as the store answers it.</summary>
    private IQueryable<ReleaseFindingRow> InArea(
        IQueryable<ReleaseFindingRow> rows, FindingListFilter filter, IEnumerable<Guid> liveAreas)
    {
        var live = liveAreas.Select(id => (Guid?)id).ToList();
        var placedIssues = db.LiveIssues().Where(issue => live.Contains(issue.AreaId));
        var placedRuns = db.Set<RunbookRunRow>().Where(run => live.Contains(run.AreaId));
        if (filter.AreaId is { } area)
        {
            rows = rows.Where(finding =>
                placedIssues.Any(issue => issue.Id == finding.FoundInIssueId && issue.AreaId == area)
                || (!placedIssues.Any(issue => issue.Id == finding.FoundInIssueId)
                    && placedRuns.Any(run => run.Id == finding.RunId && run.AreaId == area)));
        }

        if (filter.NoArea == true)
        {
            rows = rows.Where(finding =>
                !placedIssues.Any(issue => issue.Id == finding.FoundInIssueId)
                && !placedRuns.Any(run => run.Id == finding.RunId));
        }

        return rows;
    }

    private async Task<IReadOnlyDictionary<Guid, string>> AreasAsync(Guid projectId, CancellationToken cancellationToken) =>
        SortingLists.Of(await classification.VocabularyAsync(projectId, cancellationToken))
            .Areas.ToDictionary(area => area.Id, area => area.Name);

    private async Task<Context> ContextAsync(
        IReadOnlyList<ReleaseFindingRow> findings,
        IReadOnlyDictionary<Guid, string> areas,
        IEnumerable<Guid> alsoPeople,
        CancellationToken cancellationToken)
    {
        var releaseIds = findings.Select(finding => finding.ReleaseId).Distinct().ToList();
        var releases = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => releaseIds.Contains(release.Id))
            .ToDictionaryAsync(release => release.Id, cancellationToken);
        var stackIds = releases.Values.Select(release => release.StackId).Distinct().ToList();
        var stacks = await db.Set<StackRow>().AsNoTracking()
            .Where(stack => stackIds.Contains(stack.Id))
            .ToDictionaryAsync(stack => stack.Id, stack => stack.Name, cancellationToken);
        var runIds = findings.Select(finding => finding.RunId).Distinct().ToList();
        var runs = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToDictionaryAsync(run => run.Id, cancellationToken);
        var issueIds = findings
            .SelectMany(finding => new[] { finding.FoundInIssueId, finding.IssueId, finding.SameAsIssueId })
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var issues = await db.LiveIssues().AsNoTracking()
            .Where(issue => issueIds.Contains(issue.Id))
            .ToDictionaryAsync(issue => issue.Id, cancellationToken);
        var everyone = await people.ResolveAsync(
            CompanyId,
            findings.Select(finding => finding.OwnerId).OfType<Guid>().Concat(alsoPeople).ToHashSet(),
            cancellationToken);
        return new Context(
            releases, stacks, runs, issues, areas, await findingFiles.OfAsync(findings, cancellationToken), everyone);
    }

    private static FindingSummary SummaryOf(ReleaseFindingRow finding, Context context)
    {
        var release = context.Releases[finding.ReleaseId];
        var run = context.Runs[finding.RunId];
        var foundIn = finding.FoundInIssueId is { } id ? context.Issues.GetValueOrDefault(id) : null;
        var area = AreaOf(foundIn?.AreaId, run.AreaId, context.Areas);
        return new FindingSummary(
            areaId: area,
            areaName: area is { } placed ? context.Areas[placed] : null,
            byAssistant: finding.ByToken,
            closeReason: finding.CloseReason is null ? null : Enum.Parse<FindingCloseReason>(finding.CloseReason),
            createdAt: Instant.Of(finding.CreatedAt),
            foundInKey: foundIn?.IssueKey,
            id: finding.Id,
            issueKey: KeyOf(context, finding.IssueId),
            kind: Enum.Parse<FindingKind>(finding.Kind),
            missing: FindingRules.Missing(finding, context.Files[finding.Id].Any()),
            number: finding.Number,
            outcome: finding.Outcome is null ? null : Enum.Parse<FindingOutcome>(finding.Outcome),
            owner: Person(context, finding.OwnerId),
            releaseId: finding.ReleaseId,
            runId: finding.RunId,
            runNumber: run.Number,
            severity: Enum.Parse<Priority>(finding.Severity),
            stackId: finding.StackId,
            stackName: context.Stacks[release.StackId],
            status: Enum.Parse<FindingStatus>(finding.Status),
            title: finding.Title,
            version: release.Version);
    }

    private static string? KeyOf(Context context, Guid? issueId) =>
        issueId is { } id ? context.Issues.GetValueOrDefault(id)?.IssueKey : null;

    private static UserRef? Person(Context context, Guid? userId) =>
        userId is { } id ? context.People.GetValueOrDefault(id) : null;

    private async Task<IReadOnlyList<FindingNoteView>> NotesAsync(
        IReadOnlyList<ReleaseFindingNoteRow> notes,
        IReadOnlyDictionary<Guid, UserRef> everyone,
        CancellationToken cancellationToken)
    {
        var runIds = notes.Select(note => note.RunId).OfType<Guid>().Distinct().ToList();
        var numbers = await db.Set<RunbookRunRow>().AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToDictionaryAsync(run => run.Id, run => run.Number, cancellationToken);
        return notes
            .Select(note => new FindingNoteView(
                body: note.Body,
                byAssistant: note.ByToken,
                createdAt: Instant.Of(note.CreatedAt),
                createdBy: everyone[note.CreatedBy],
                id: note.Id,
                runId: note.RunId,
                runNumber: note.RunId is { } run ? numbers[run] : null))
            .ToList();
    }

    private async Task<FindingMark?> MarkOfAsync(Guid? findingId, CancellationToken cancellationToken)
    {
        if (findingId is not { } id)
        {
            return null;
        }

        var marked = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .SingleAsync(finding => finding.Id == id, cancellationToken);
        var issueKey = await db.LiveIssues()
            .Where(issue => issue.Id == marked.IssueId)
            .Select(issue => issue.IssueKey)
            .SingleOrDefaultAsync(cancellationToken);
        return new FindingMark(
            marked.Id, issueKey, Enum.Parse<FindingKind>(marked.Kind), marked.Number, marked.ReleaseId,
            Enum.Parse<FindingStatus>(marked.Status), marked.Title);
    }

    private async Task<string?> TestKeyAsync(Guid? testId, CancellationToken cancellationToken) =>
        testId is { } id
            ? (await db.Set<RunbookTestRow>().AsNoTracking().SingleAsync(test => test.Id == id, cancellationToken)).Key
            : null;

    /// <summary>What a set of findings is shown with, read once for all of them.</summary>
    private sealed record Context(
        IReadOnlyDictionary<Guid, ReleaseRow> Releases,
        IReadOnlyDictionary<Guid, string> Stacks,
        IReadOnlyDictionary<Guid, RunbookRunRow> Runs,
        IReadOnlyDictionary<Guid, IssueRow> Issues,
        IReadOnlyDictionary<Guid, string> Areas,
        ILookup<Guid, AttachmentRow> Files,
        IReadOnlyDictionary<Guid, UserRef> People);
}
