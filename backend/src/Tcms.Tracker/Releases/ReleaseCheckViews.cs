using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;
using StackRow = Tcms.Tracker.Persistence.Stack;

namespace Tcms.Tracker.Releases;

/// <summary>
/// Release checks on the wire, with the release, the person and the files each one names. Ungated: the caller has passed the
/// project gate.
/// </summary>
internal sealed class ReleaseCheckViews(
    TcmsDbContext db, IssueFiles files, CheckFiles checkFiles, IPeopleDirectory people, ICompanyContext companyContext)
{
    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <summary>Where a smoke test's file is served (<c>getSmokeTestFile</c>).</summary>
    public static string SmokeTestFileUrl(Guid releaseId, Guid checkId, Guid attachmentId) =>
        $"/api/v1/releases/{releaseId:D}/smoke-tests/{checkId:D}/attachments/{attachmentId:D}/content";

    /// <summary>The verdicts of one issue, of one release or of several, in the order given.</summary>
    public async Task<IReadOnlyList<TestVerdict>> VerdictsAsync(
        string issueKey, IReadOnlyList<ReleaseCheckRow> checks, CancellationToken cancellationToken)
    {
        if (checks.Count == 0)
        {
            return [];
        }

        var releaseIds = checks.Select(check => check.ReleaseId).Distinct().ToList();
        var releases = await db.Set<ReleaseRow>().AsNoTracking()
            .Where(release => releaseIds.Contains(release.Id))
            .Join(
                db.Set<StackRow>(), release => release.StackId, stack => stack.Id,
                (release, stack) => new { release.Id, release.Version, StackName = stack.Name })
            .ToDictionaryAsync(release => release.Id, cancellationToken);
        var everyone = await RecordersAsync(checks, cancellationToken);
        var attached = await AttachedAsync(checks, file => IssueFiles.Url(issueKey, file.Id), cancellationToken);
        return checks
            .Select(check => new TestVerdict(
                attachments: attached(check.Id),
                @checked: check.Surface,
                id: check.Id,
                note: check.Note,
                recordedAt: Instant.Of(check.CreatedAt),
                recordedBy: everyone[check.CreatedBy],
                releaseId: check.ReleaseId,
                result: check.Outcome,
                stackName: releases[check.ReleaseId].StackName,
                version: releases[check.ReleaseId].Version))
            .ToList();
    }

    /// <summary>
    /// The newest smoke test recorded since the release was marked in production, or null when there is none or the release
    /// is not in production: undoing the mark leaves the earlier ones behind it.
    /// </summary>
    public async Task<SmokeTest?> CurrentSmokeTestAsync(ReleaseRow release, CancellationToken cancellationToken)
    {
        if (release.ProductionAt is not { } marked
            || await db.SmokeTestsOf(release.Id).Where(check => check.CreatedAt >= marked)
                .FirstOrDefaultAsync(cancellationToken) is not { } current)
        {
            return null;
        }

        var everyone = await RecordersAsync([current], cancellationToken);
        var attached = await AttachedAsync(
            [current], file => SmokeTestFileUrl(release.Id, current.Id, file.Id), cancellationToken);
        return new SmokeTest(
            attachments: attached(current.Id),
            id: current.Id,
            note: current.Note,
            recordedAt: Instant.Of(current.CreatedAt),
            recordedBy: everyone[current.CreatedBy],
            result: Enum.Parse<SmokeTestResult>(current.Result));
    }

    private Task<IReadOnlyDictionary<Guid, UserRef>> RecordersAsync(
        IReadOnlyList<ReleaseCheckRow> checks, CancellationToken cancellationToken) =>
        people.ResolveAsync(CompanyId, checks.Select(check => check.CreatedBy).ToHashSet(), cancellationToken);

    /// <summary>The files of each of the checks, oldest upload first.</summary>
    private async Task<Func<Guid, IReadOnlyList<AttachmentView>>> AttachedAsync(
        IReadOnlyList<ReleaseCheckRow> checks, Func<AttachmentRow, string> url, CancellationToken cancellationToken)
    {
        var rows = await checkFiles.OfChecksAsync(checks.Select(check => check.Id).ToList(), cancellationToken);
        var views = (await files.ViewsAsync(rows.SelectMany(each => each).ToList(), url, cancellationToken))
            .ToDictionary(view => view.Id);
        return checkId => rows[checkId].Select(row => views[row.Id]).ToList();
    }
}
