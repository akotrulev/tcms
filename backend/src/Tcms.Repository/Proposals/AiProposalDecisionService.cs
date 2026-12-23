using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using CaseView = Tcms.Http.Contract.TestCase;

namespace Tcms.Repository.Proposals;

/// <summary>
/// Accepting and rejecting a proposal: the boundary itself (the Java <c>AiProposalDecisionService</c>). Accept is a create — this class reads the
/// stored payload, which is already a case request, and hands it to the create service, so the case enters at <c>DRAFT</c>, version 1 is written
/// by the create, and the author is the accepting person. There is no path from a model to an approved case because there is no path from a model
/// to a case.
/// </summary>
/// <remarks>
/// <para>
/// A credential may not decide, and no permission can say so (see <see cref="ProposalWrite.CredentialRefused"/>). Rejecting is gated identically:
/// a credential that could clear the queue could hide its own bad proposals.
/// </para>
/// <para>
/// A claim is checked here and written elsewhere: a <c>doc_link</c> is the documentation module's row, so accept resolves every claim against the
/// project before the create, as field errors on <c>verifies[n].blockId</c>, and records <c>repository.proposal_accepted</c> for that module's
/// handler. A proposal either becomes a case with all of its links or stays a proposal. The same event names the issue a case was
/// proposed for (plan 047), and the tracker module links the two.
/// </para>
/// <para>
/// The create is handed a key derived from the proposal id, so two reviewers pressing Accept together produce one case. The create commits on its
/// own transaction and the decision on a second (plan 027 D26); a decision that did not land is healed by the next accept, which the key turns into
/// a replay of the create.
/// </para>
/// </remarks>
internal sealed class AiProposalDecisionService(
    TcmsDbContext db,
    ProjectScope scope,
    AiProposalService proposals,
    CaseCreateService creation,
    ProposalClaims claimsInProject,
    IOutbox outbox,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids)
{
    private const string CreateCase = "case:create";
    private const string AuditTarget = "ai_proposal";
    private const string Accepted = "accepted";
    private const string Rejected = "rejected";

    /// <summary>Bounded so a rejection note cannot be unbounded storage on a table nothing prunes.</summary>
    public const int MaxNote = 2000;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    /// <param name="edited">The case the reviewer edited, created in place of the filed one, or null to accept it as filed.</param>
    public Task<ProposalWrite> AcceptAsync(
        Guid userId, Guid projectId, Guid proposalId, CaseRequest? edited, CancellationToken cancellationToken) =>
        DecideAsync(Accepted, userId, projectId, proposalId, (proposal, ct) => AcceptOneAsync(userId, proposal, edited, ct), cancellationToken);

    public Task<ProposalWrite> RejectAsync(Guid userId, Guid projectId, Guid proposalId, string? note, CancellationToken cancellationToken) =>
        DecideAsync(Rejected, userId, projectId, proposalId, (proposal, ct) => RejectOneAsync(userId, proposal, note, ct), cancellationToken);

    private async Task<ProposalWrite> DecideAsync(
        string verdict,
        Guid userId,
        Guid projectId,
        Guid proposalId,
        Func<AiProposal, CancellationToken, Task<ProposalWrite>> decision,
        CancellationToken cancellationToken)
    {
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.ProposalDecideSpan);
        activity?.SetTag(RepositoryTelemetry.Verdict, verdict);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await GateAsync(userId, projectId, proposalId, decision, cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (Exception failure) when (failure is not OperationCanceledException)
        {
            activity.Failed(failure);
            throw;
        }
    }

    private async Task<ProposalWrite> GateAsync(
        Guid userId, Guid projectId, Guid proposalId, Func<AiProposal, CancellationToken, Task<ProposalWrite>> decision, CancellationToken cancellationToken)
    {
        switch (await scope.WriteGateAsync(userId, projectId, CreateCase, cancellationToken))
        {
            case ProjectScope.Gate.Denied:
                return new ProposalWrite.Forbidden();
            case ProjectScope.Gate.Unreachable:
                return new ProposalWrite.NotFound();
        }

        if (token.Token is not null)
        {
            return new ProposalWrite.CredentialRefused();
        }

        var proposal = await db.Set<AiProposal>().FirstOrDefaultAsync(row => row.Id == proposalId && row.ProjectId == projectId, cancellationToken);
        return proposal is null ? new ProposalWrite.NotFound() : await decision(proposal, cancellationToken);
    }

    private async Task<ProposalWrite> AcceptOneAsync(
        Guid userId, AiProposal proposal, CaseRequest? edited, CancellationToken cancellationToken)
    {
        if (proposal.Status == AiProposal.Rejected)
        {
            return new ProposalWrite.AlreadyDecided(AiProposal.Rejected);
        }

        if (proposal.Status == AiProposal.Accepted)
        {
            return await proposals.RenderAcceptedCaseAsync(proposal, cancellationToken) is { } already
                ? new ProposalWrite.AlreadyAccepted(already)
                : new ProposalWrite.AlreadyDecided(AiProposal.Accepted);
        }

        if ((edited ?? ReadPayload(proposal)) is not { } payload)
        {
            return Invalid("testCase", "This proposal can no longer be read as a test case. Reject it.");
        }

        var claims = AiProposalService.ClaimsOf(proposal);
        var claimErrors = await claimsInProject.ErrorsAsync(proposal.ProjectId, claims, cancellationToken);
        if (claimErrors.Count > 0)
        {
            return new ProposalWrite.Invalid(claimErrors);
        }

        return await creation.CreateAsync(userId, proposal.ProjectId, payload, "ai-proposal:" + proposal.Id.ToString("D"), cancellationToken) switch
        {
            CaseWrite.NotFound => new ProposalWrite.NotFound(),
            CaseWrite.Forbidden => new ProposalWrite.Forbidden(),
            CaseWrite.Invalid invalid => new ProposalWrite.Invalid(invalid.Errors),
            CaseWrite.Created created => new ProposalWrite.Accepted(await RecordAcceptedAsync(userId, proposal, claims, created.View, edited is not null, cancellationToken)),
            CaseWrite.Replayed replayed => new ProposalWrite.Accepted(await RecordAcceptedAsync(userId, proposal, claims, replayed.View, edited is not null, cancellationToken)),
            var other => throw new InvalidOperationException($"A {other.Name} case write was mapped as an accept."),
        };
    }

    private async Task<CaseView> RecordAcceptedAsync(
        Guid userId, AiProposal proposal, IReadOnlyList<ProposalClaim> claims, CaseView created, bool edited,
        CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        proposal.Accept(created.Id, userId, now);
        var changes = new JsonObject { ["caseKey"] = created.Key, ["verdictSource"] = proposal.VerdictSource, ["verifies"] = claims.Count };
        if (edited)
        {
            changes["edited"] = true;
        }

        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, proposal.ProjectId, userId, token.Token?.TokenId, "ai_proposal.accepted", AuditTarget, [proposal.Id],
            changes.ToJsonString(), now));

        // Nothing when nothing was claimed and no issue is named: an event no handler has anything to do for is a whole delivery cycle and a row
        // per accepted proposal that says something happened. Recorded inside this transaction, so the notice and the decision commit together.
        if (claims.Count > 0 || proposal.IssueId is not null)
        {
            outbox.Record(
                ProposalAcceptedEvent.Aggregate,
                proposal.Id,
                OutboxEvents.ProposalAccepted,
                new ProposalAcceptedEvent(proposal.Id, proposal.ProjectId, created.Id, userId, claims, proposal.IssueId));
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.ProposalsDecided.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Verdict, Accepted));
        return created;
    }

    private async Task<ProposalWrite> RejectOneAsync(Guid userId, AiProposal proposal, string? note, CancellationToken cancellationToken)
    {
        if (proposal.Status == AiProposal.Accepted)
        {
            return new ProposalWrite.AlreadyDecided(AiProposal.Accepted);
        }

        if (note is { Length: > MaxNote })
        {
            return Invalid("note", $"Keep the note under {MaxNote} characters.");
        }

        // Already in the state asked for: answered, and the first rejection's note is kept, because overwriting it would let a second click erase
        // the reason the decision was actually made for.
        if (proposal.Status == AiProposal.Rejected)
        {
            return new ProposalWrite.Rejected(await proposals.RenderAsync(proposal, cancellationToken));
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        proposal.Reject(userId, note, now);
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, proposal.ProjectId, userId, token.Token?.TokenId, "ai_proposal.rejected", AuditTarget, [proposal.Id],
            new JsonObject { ["verdictSource"] = proposal.VerdictSource }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.ProposalsDecided.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Verdict, Rejected));
        return new ProposalWrite.Rejected(await proposals.RenderAsync(proposal, cancellationToken));
    }

    /// <summary>
    /// The stored payload as a case request, or null when it cannot be read: one stored before a field left the request. The reviewer is told to
    /// reject it, the only decision left that can be made about it.
    /// </summary>
    internal static CaseRequest? ReadPayload(AiProposal proposal)
    {
        try
        {
            return JsonSerializer.Deserialize<CaseRequest>(proposal.Payload, TcmsJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ProposalWrite.Invalid Invalid(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });
}
