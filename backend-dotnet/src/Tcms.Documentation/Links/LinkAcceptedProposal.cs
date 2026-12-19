using Microsoft.Extensions.Logging;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Documentation.Links;

/// <summary>
/// Writes the links a reviewer consented to when they accepted a generated proposal — the Java <c>LinkAcceptedProposal</c>. All of
/// one delivery's links commit together. A repeat writes nothing, because re-asserting a recorded link is not an error; a target that
/// has gone since the accept is skipped, because no retry brings it back.
/// </summary>
internal sealed partial class LinkAcceptedProposal(
    TcmsDbContext db, BlockLinkService links, ILogger<LinkAcceptedProposal> logger)
    : IOutboxHandler<ProposalAcceptedPayload>
{
    public async Task HandleAsync(OutboxMessage message, ProposalAcceptedPayload payload, CancellationToken cancellationToken)
    {
        using var activity = DocumentationTelemetry.Source.StartActivity(DocumentationTelemetry.LinkWriteSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, message.CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, payload.ProjectId);
        activity?.SetTag(TelemetryAttributes.UserId, payload.AcceptedBy);
        activity?.SetTag(DocumentationTelemetry.KindTag, DocumentationTelemetry.BlockKind);
        activity?.SetTag(DocumentationTelemetry.OperationTag, DocumentationTelemetry.Create);
        try
        {
            var written = await WriteAsync(payload, cancellationToken);
            DocumentationTelemetry.CountLinks(written, DocumentationTelemetry.BlockKind, DocumentationTelemetry.Create);
            LogLinked(payload.ProposalId, written, payload.Verifies.Count);
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>Stages each claim once and saves them together: a payload may claim one block twice, and the first claim holds.</summary>
    private async Task<int> WriteAsync(ProposalAcceptedPayload payload, CancellationToken cancellationToken)
    {
        var claims = payload.Verifies
            .Select(target => (
                target.PageId,
                target.BlockId,
                // A word outside the three was refused at filing. Defaulting it here would mint a coverage claim nobody made.
                Relationship: target.Relationship is null ? LinkRelationships.Verifies : LinkRelationships.Parse(target.Relationship)))
            .Where(claim => claim.Relationship is not null)
            .DistinctBy(claim => (claim.PageId, claim.BlockId));

        var written = 0;
        foreach (var (pageId, blockId, relationship) in claims)
        {
            if (await links.StageAcceptedAsync(
                    payload.ProjectId, pageId, blockId, payload.CaseId, relationship!, payload.AcceptedBy, cancellationToken))
            {
                written++;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        return written;
    }

    [LoggerMessage(LogLevel.Information, "Accepted proposal {ProposalId}: {Written} of {Claimed} claimed links written")]
    private partial void LogLinked(Guid proposalId, int written, int claimed);
}
