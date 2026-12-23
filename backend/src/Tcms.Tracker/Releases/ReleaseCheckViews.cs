using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Attachments;
using Tcms.Tracker.Releases.Runs;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using AttachmentView = Tcms.Http.Contract.Attachment;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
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

    /// <summary>
    /// The verdicts of one issue, of one release or of several, in the order given. None carries run evidence:
    /// <see cref="RunReader.WithEvidenceAsync"/> adds it where a read owes it.
    /// </summary>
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
        var runIds = checks.Select(check => check.RunId).OfType<Guid>().Distinct().ToList();
        var runNumbers = await db.RunNumbersAsync(runIds, cancellationToken);
        var findingIds = checks.Select(check => check.FindingId).OfType<Guid>().Distinct().ToList();
        var findingNumbers = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .Where(finding => findingIds.Contains(finding.Id))
            .ToDictionaryAsync(finding => finding.Id, finding => finding.Number, cancellationToken);
        var everyone = await RecordersAsync(checks, cancellationToken);
        var attached = await AttachedAsync(checks, file => IssueFiles.Url(issueKey, file.Id), cancellationToken);
        return checks
            .Select(check => new TestVerdict(
                attachments: attached(check.Id),
                byRun: check.ByRun,
                @checked: check.Surface,
                finding: null,
                findingId: check.FindingId,
                findingNumber: check.FindingId is { } finding ? findingNumbers[finding] : null,
                id: check.Id,
                note: check.Note,
                recordedAt: Instant.Of(check.CreatedAt),
                recordedBy: everyone[check.CreatedBy],
                releaseId: check.ReleaseId,
                result: check.Outcome,
                runEvidence: null,
                runId: check.RunId,
                runNumber: check.RunId is { } run ? runNumbers[run] : null,
                stackName: releases[check.ReleaseId].StackName,
                version: releases[check.ReleaseId].Version))
            .ToList();
    }

    /// <summary>The smoke test that counts (<c>CurrentSmokeTestRowAsync</c>), or null.</summary>
    public async Task<SmokeTest?> CurrentSmokeTestAsync(ReleaseRow release, CancellationToken cancellationToken) =>
        await db.CurrentSmokeTestRowAsync(release, cancellationToken) is { } current
            ? (await SmokeTestsAsync(release.Id, [current], cancellationToken))[0]
            : null;

    /// <summary>The smoke tests of one release, in the order given.</summary>
    public async Task<IReadOnlyList<SmokeTest>> SmokeTestsAsync(
        Guid releaseId, IReadOnlyList<ReleaseCheckRow> checks, CancellationToken cancellationToken)
    {
        if (checks.Count == 0)
        {
            return [];
        }

        var everyone = await RecordersAsync(checks, cancellationToken);
        var attached = await AttachedAsync(
            checks, file => SmokeTestFileUrl(releaseId, file.OwnerId, file.Id), cancellationToken);
        return checks
            .Select(check => new SmokeTest(
                attachments: attached(check.Id),
                id: check.Id,
                note: check.Note,
                recordedAt: Instant.Of(check.CreatedAt),
                recordedBy: everyone[check.CreatedBy],
                result: Enum.Parse<SmokeTestResult>(check.Result)))
            .ToList();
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
