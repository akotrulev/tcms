using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Storage;
using Tcms.Tenancy.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using ReleaseFindingRow = Tcms.Tracker.Persistence.ReleaseFinding;
using RunbookRunResultRow = Tcms.Tracker.Persistence.RunbookRunResult;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The files of a finding (plan 046): its own, and those of the test result it cites, which stay the result's. Both are
/// served on the finding's paths, and on the paths of the issue a finding is logged to; only its own are removed, on the
/// finding's path and while it is not logged.
/// </summary>
internal sealed class FindingFiles(
    TcmsDbContext db, ProjectScope scope, IAttachmentStore store, TrackerAudit audit, TimeProvider time)
{
    public static string Url(Guid releaseId, Guid findingId, Guid attachmentId) =>
        $"/api/v1/releases/{releaseId:D}/findings/{findingId:D}/attachments/{attachmentId:D}/content";

    public IQueryable<AttachmentRow> OwnRows(Guid findingId)
    {
        var onFinding = AttachmentOwner.Finding.ColumnValue();
        return db.Set<AttachmentRow>().Where(file => file.OwnerType == onFinding && file.OwnerId == findingId);
    }

    /// <summary>Each finding's own files and its cited result's, oldest upload first, in two reads however many are asked.</summary>
    public async Task<ILookup<Guid, AttachmentRow>> OfAsync(
        IReadOnlyCollection<ReleaseFindingRow> findings, CancellationToken cancellationToken)
    {
        var cited = await CitedResultsAsync(findings, cancellationToken);
        var onFinding = AttachmentOwner.Finding.ColumnValue();
        var onResult = AttachmentOwner.RunResult.ColumnValue();
        var findingIds = findings.Select(finding => finding.Id).ToList();
        var resultIds = cited.Values.Distinct().ToList();
        var rows = await db.Set<AttachmentRow>().AsNoTracking()
            .Where(file => (file.OwnerType == onFinding && findingIds.Contains(file.OwnerId))
                || (file.OwnerType == onResult && resultIds.Contains(file.OwnerId)))
            .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);
        return findings
            .SelectMany(finding => rows
                .Where(file => file.OwnerType == onFinding
                    ? file.OwnerId == finding.Id
                    : cited.TryGetValue(finding.Id, out var result) && file.OwnerId == result)
                .Select(file => (finding.Id, File: file)))
            .ToLookup(pair => pair.Id, pair => pair.File);
    }

    /// <summary>
    /// The files an issue shows for the findings logged to it, their cited results' included, each once and oldest upload
    /// first. They are not the issue's own (<see cref="IssueFiles.RowsOf"/>): nothing that removes the issue's removes them.
    /// </summary>
    public async Task<IReadOnlyList<AttachmentRow>> LoggedToAsync(Guid issueId, CancellationToken cancellationToken)
    {
        var logged = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .Where(finding => finding.IssueId == issueId)
            .ToListAsync(cancellationToken);
        if (logged.Count == 0)
        {
            return [];
        }

        return (await OfAsync(logged, cancellationToken))
            .SelectMany(files => files)
            .DistinctBy(file => file.Id)
            .OrderBy(file => file.CreatedAt).ThenBy(file => file.Id)
            .ToList();
    }

    /// <summary>
    /// Null for a finding the caller cannot see, an id that is no file of it, and a row whose bytes are gone: an empty 200
    /// would hand over a corrupt file.
    /// </summary>
    public async Task<IssueFileDownload?> OpenAsync(
        Guid userId, Guid releaseId, Guid findingId, Guid attachmentId, CancellationToken cancellationToken)
    {
        var finding = await db.Set<ReleaseFindingRow>().AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == findingId && row.ReleaseId == releaseId, cancellationToken);
        if (finding is null || await scope.VisibleAsync(userId, finding.ProjectId, cancellationToken) is null)
        {
            return null;
        }

        var file = (await OfAsync([finding], cancellationToken))[finding.Id].SingleOrDefault(row => row.Id == attachmentId);
        return file is not null && store.Open(file.StorageKey) is { } blob
            ? new IssueFileDownload(file.Filename, file.ContentType, blob)
            : null;
    }

    /// <summary>One file's row and the audit line naming it, both left for the caller's save.</summary>
    public void Remove(Guid userId, ReleaseFindingRow finding, AttachmentRow file)
    {
        db.Remove(file);
        audit.Record(
            finding.ProjectId, userId, "release.file_removed", "release", finding.ReleaseId,
            new JsonObject { ["findingId"] = finding.Id, ["filename"] = file.Filename }, time.GetUtcNow());
    }

    /// <summary>The result each finding cites, keyed by the finding; one that cites none is absent.</summary>
    private async Task<IReadOnlyDictionary<Guid, Guid>> CitedResultsAsync(
        IReadOnlyCollection<ReleaseFindingRow> findings, CancellationToken cancellationToken)
    {
        var citing = findings.Where(finding => finding.TestId is not null).ToList();
        if (citing.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        var runIds = citing.Select(finding => finding.RunId).Distinct().ToList();
        var testIds = citing.Select(finding => finding.TestId.GetValueOrDefault()).Distinct().ToList();
        var results = (await db.Set<RunbookRunResultRow>().AsNoTracking()
                .Where(result => runIds.Contains(result.RunId) && testIds.Contains(result.TestId))
                .Select(result => new { result.Id, result.RunId, result.TestId })
                .ToListAsync(cancellationToken))
            .ToDictionary(result => (result.RunId, result.TestId), result => result.Id);
        var cited = new Dictionary<Guid, Guid>();
        foreach (var finding in citing)
        {
            if (results.TryGetValue((finding.RunId, finding.TestId.GetValueOrDefault()), out var result))
            {
                cited[finding.Id] = result;
            }
        }

        return cited;
    }
}
