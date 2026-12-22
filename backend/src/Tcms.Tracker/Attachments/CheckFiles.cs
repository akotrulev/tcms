using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using ReleaseCheckRow = Tcms.Tracker.Persistence.ReleaseCheck;
using ReleaseRow = Tcms.Tracker.Persistence.Release;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The files of release checks (plan 043). A verdict's files are served and removed on its issue's attachment paths and are
/// not among the issue's own (<see cref="IssueFiles.RowsOf"/>); a smoke test's are served on its release's. Ungated: the
/// caller has passed the project gate.
/// </summary>
internal sealed class CheckFiles(TcmsDbContext db)
{
    /// <summary>Every file of a verdict on the issue, whichever release it was recorded in.</summary>
    public IQueryable<AttachmentRow> RowsOf(Guid issueId)
    {
        var onCheck = AttachmentOwner.ReleaseCheck.ColumnValue();
        var checks = db.Set<ReleaseCheckRow>().Where(check => check.IssueId == issueId).Select(check => check.Id);
        return db.Set<AttachmentRow>().Where(file => file.OwnerType == onCheck && checks.Contains(file.OwnerId));
    }

    /// <summary>The files of one smoke test of the release; none for a check that is another release's or a verdict.</summary>
    public IQueryable<AttachmentRow> OfSmokeTest(Guid releaseId, Guid checkId)
    {
        var onCheck = AttachmentOwner.ReleaseCheck.ColumnValue();
        var checks = db.Set<ReleaseCheckRow>()
            .Where(check => check.Id == checkId && check.ReleaseId == releaseId && check.IssueId == null)
            .Select(check => check.Id);
        return db.Set<AttachmentRow>().Where(file => file.OwnerType == onCheck && checks.Contains(file.OwnerId));
    }

    /// <summary>The files of each of <paramref name="checkIds"/> that has any, oldest upload first.</summary>
    public async Task<ILookup<Guid, AttachmentRow>> OfChecksAsync(
        IReadOnlyCollection<Guid> checkIds, CancellationToken cancellationToken)
    {
        var onCheck = AttachmentOwner.ReleaseCheck.ColumnValue();
        var rows = checkIds.Count == 0
            ? []
            : await db.Set<AttachmentRow>().AsNoTracking()
                .Where(file => file.OwnerType == onCheck && checkIds.Contains(file.OwnerId))
                .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
                .ToListAsync(cancellationToken);
        return rows.ToLookup(file => file.OwnerId);
    }

    /// <summary>
    /// Whether the release of the check holding the file is closed, holding that release against a close until the caller's
    /// transaction ends.
    /// </summary>
    public async Task<bool> HoldsClosedReleaseAsync(AttachmentRow file, CancellationToken cancellationToken)
    {
        var releaseId = await db.Set<ReleaseCheckRow>()
            .Where(check => check.Id == file.OwnerId)
            .Select(check => check.ReleaseId)
            .SingleAsync(cancellationToken);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM release WHERE id = {releaseId} FOR SHARE", cancellationToken);
        return await db.Set<ReleaseRow>()
            .AnyAsync(release => release.Id == releaseId && release.Status == nameof(ReleaseStatus.CLOSED), cancellationToken);
    }
}
