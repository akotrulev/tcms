using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ReleaseAreaRow = Tcms.Tracker.Persistence.ReleaseArea;
using ReleasePackEntryRow = Tcms.Tracker.Persistence.ReleasePackEntry;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// A part of a cut release with its sheet (plan 044). Which issues the part holds and in what order is the release page's
/// answer (<see cref="ReleaseContentsReader"/>). Ungated: the caller has passed the project gate.
/// </summary>
internal sealed class PackReader(
    TcmsDbContext db,
    ReleaseContentsReader contents,
    PackMaterialReader materials,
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

    /// <summary>Each of the listed issues with its entry, in the order given.</summary>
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
        return listed
            .Select(issue =>
            {
                var row = rows[issue.Key];
                return new PackIssue(
                    checks: [],
                    entry: entries.GetValueOrDefault(row.Id) is { } entry
                        ? EntryOf(entry, row.StatusEnteredAt, issue.TestState, sources[row.Id].Version(), everyone)
                        : null,
                    failed: PackRules.FailedOf(issue.TestState, issue.Verdict),
                    key: issue.Key,
                    mustTest: PackRules.MustTest(issue),
                    needs: issue.Needs,
                    run: null,
                    testState: issue.TestState,
                    title: issue.Title);
            })
            .ToList();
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
