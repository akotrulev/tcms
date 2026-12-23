using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Storage;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using Tcms.Tracker.Issues;
using Tcms.Tracker.Persistence;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;
using UploadLinkView = Tcms.Http.Contract.UploadLink;

namespace Tcms.Tracker.Attachments;

/// <summary>
/// The one-time upload link's rows. <see cref="IssueAsync"/> and <see cref="IssueForProjectAsync"/> run for a signed-in caller; <see cref="CheckAsync"/> and
/// <see cref="StoreAsync"/> run in a scope <see cref="UploadLinkRedeemer"/> entered in the company the link's lookup names,
/// and answer for whoever issued the link.
/// </summary>
internal sealed class UploadLinkService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectAccess access,
    IssueFiles files,
    ICompanyContext companyContext,
    IOptions<InvitationOptions> publicOrigin,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string WriteIssue = "issue:write";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<TrackerGate<UploadLinkView>> IssueAsync(Guid userId, string key, CancellationToken cancellationToken)
    {
        if (await db.LiveByKeyAsync(key, cancellationToken) is not { } issue)
        {
            return new TrackerGate<UploadLinkView>.Unreachable();
        }

        return await TracedAsync(
            userId, issue.ProjectId,
            () => UploadLink.Issue(ids.NewId(), CompanyId, issue.ProjectId, issue.Id, userId, time.GetUtcNow()),
            cancellationToken);
    }

    /// <summary>A link for a file that belongs to no issue yet (plan 045), such as a run result's.</summary>
    public Task<TrackerGate<UploadLinkView>> IssueForProjectAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken) =>
        TracedAsync(
            userId, projectId,
            () => UploadLink.ForProject(ids.NewId(), CompanyId, projectId, userId, time.GetUtcNow()),
            cancellationToken);

    private async Task<TrackerGate<UploadLinkView>> TracedAsync(
        Guid userId, Guid projectId, Func<UploadLink> link, CancellationToken cancellationToken)
    {
        using var activity = TrackerTelemetry.Source.StartActivity(TrackerTelemetry.UploadLinkIssueSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var gate = await scope.GatedAsync(
                userId, projectId, WriteIssue,
                _ => SaveLinkAsync(link(), cancellationToken), cancellationToken);
            activity?.SetTag(
                TelemetryAttributes.Outcome, gate is TrackerGate<UploadLinkView>.Allowed ? "issued" : "forbidden");
            return gate;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<UploadLinkView> SaveLinkAsync(UploadLink link, CancellationToken cancellationToken)
    {
        var secret = UploadLinkSecret.Mint();
        db.Add(link);
        db.Add(UploadLinkLookup.For(UploadLinkSecret.Digest(secret), link));
        await db.SaveChangesAsync(cancellationToken);
        TrackerTelemetry.UploadLinksIssued.Add(1);
        return new UploadLinkView(Instant.Of(link.ExpiresAt), UrlOf(publicOrigin.Value.BaseUrl, secret));
    }

    /// <summary>Asked before a byte of the body is read. The link is there: its lookup row cannot outlive it.</summary>
    public async Task<LinkRedemption> CheckAsync(Guid linkId, CancellationToken cancellationToken)
    {
        var link = await db.Set<UploadLink>().AsNoTracking().SingleAsync(row => row.Id == linkId, cancellationToken);
        if (!link.TakesAFileAt(time.GetUtcNow()))
        {
            return new LinkRedemption.Expired();
        }

        return await IssuerMayWriteAsync(link, cancellationToken)
            ? new LinkRedemption.Open(link)
            : new LinkRedemption.Forbidden();
    }

    /// <summary>
    /// Spends the link and stores the staged bytes as its issuer's draft, in one transaction. The spending comes first and is
    /// conditional, so of two sends at once one waits on the row and finds it spent. A link that expired while its file was
    /// on the way still takes it: the expiry was judged when the request arrived.
    /// </summary>
    public async Task<LinkRedemption> StoreAsync(
        UploadLink link, string storageKey, BlobUpload upload, StagedBlob staged, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var now = time.GetUtcNow();
        var spent = await db.Set<UploadLink>().Where(row => row.Id == link.Id && row.UsedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.UsedAt, now.UtcDateTime), cancellationToken);
        if (spent == 0)
        {
            return new LinkRedemption.Expired();
        }

        if (!await IssuerMayWriteAsync(link, cancellationToken))
        {
            // Disposing the transaction leaves the link unspent.
            return new LinkRedemption.Forbidden();
        }

        var draft = AttachmentRow.ForDraft(
            ids.NewId(), link.CompanyId, link.ProjectId, storageKey, upload, staged.Written, link.CreatedBy, now);
        db.Add(draft);
        await db.SaveChangesAsync(cancellationToken);
        staged.Publish();
        await transaction.CommitAsync(cancellationToken);
        TrackerTelemetry.AttachmentSize.Record(draft.SizeBytes);
        return new LinkRedemption.Stored(await files.DraftViewAsync(draft, cancellationToken));
    }

    /// <summary>The link on the instance's public address, the one origin configured for links sent out of it.</summary>
    internal static string UrlOf(Uri publicOrigin, string secret) =>
        $"{publicOrigin.ToString().TrimEnd('/')}/api/v1/upload-links/{secret}";

    private Task<bool> IssuerMayWriteAsync(UploadLink link, CancellationToken cancellationToken) =>
        access.CanDoAsync(link.CreatedBy, link.ProjectId, WriteIssue, cancellationToken);
}
