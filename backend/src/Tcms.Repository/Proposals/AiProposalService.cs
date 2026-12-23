using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Project;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using CaseView = Tcms.Http.Contract.TestCase;

namespace Tcms.Repository.Proposals;

/// <summary>
/// Filing and reading proposals: <c>ai_proposal</c>'s writer, and the surface a generation agent reaches (the Java <c>AiProposalService</c>).
/// It creates no cases: <see cref="AiProposalDecisionService"/> owns the accept path and delegates to the create service, so nothing here
/// writes a <c>test_case</c> row.
/// </summary>
/// <remarks>
/// Filing costs <c>case:create</c>, the arm the <c>Agent</c> role exists for. Reading costs project visibility alone, like every read in this
/// module. The idempotency lookup runs before validation: a retry of a filing that succeeded answers with the proposal it made even if the
/// payload has since drifted, because the client is asking "did my intent land".
/// </remarks>
internal sealed partial class AiProposalService(
    TcmsDbContext db,
    ProjectScope scope,
    ProposalIssues issues,
    IProjectClassification classification,
    CaseOwners owners,
    CaseRenderer renderer,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<AiProposalService> logger) : IAiProposalService
{
    private const string CreateCase = "case:create";
    private const string IdempotencyIndex = "ai_proposal_created_idempotency_key_idx";
    private const int MaxPageSize = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<ProposalWrite> FileAsync(
        Guid userId, Guid projectId, AiProposalBody? request, string? idempotencyKey, CancellationToken cancellationToken) =>
        await scope.WriteGateAsync(userId, projectId, CreateCase, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await StoreAsync(userId, projectId, request, idempotencyKey, cancellationToken),
            ProjectScope.Gate.Denied => new ProposalWrite.Forbidden(),
            _ => new ProposalWrite.NotFound(),
        };

    /// <param name="issueKey">Only the proposals made for that issue; null lists every one. A key naming no issue of the project lists none.</param>
    public async Task<ProposalWrite> ListAsync(
        Guid userId, Guid projectId, string? status, string? issueKey, int page, int size, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return new ProposalWrite.NotFound();
        }

        var effectiveSize = Math.Clamp(size, 1, MaxPageSize);
        var effectivePage = Math.Max(page, 0);
        var wanted = status ?? AiProposal.Pending;
        var matching = db.Set<AiProposal>().AsNoTracking().Where(row => row.ProjectId == projectId && row.Status == wanted);
        if (issueKey is not null)
        {
            if (await issues.FindAsync(projectId, issueKey, cancellationToken) is not { } issue)
            {
                return new ProposalWrite.Listed(new AiProposalPageView([], effectivePage, effectiveSize, 0));
            }

            matching = matching.Where(row => row.IssueId == issue.Id);
        }

        var rows = await matching.OrderByDescending(row => row.CreatedAt).ThenBy(row => row.Id)
            .Skip(effectivePage * effectiveSize).Take(effectiveSize).ToListAsync(cancellationToken);
        var authors = await owners.ResolveAsync(CompanyId, [.. rows.Select(row => row.CreatedBy).Distinct()], cancellationToken);
        var keys = await issues.KeysAsync([.. rows.Select(row => row.IssueId).OfType<Guid>().Distinct()], cancellationToken);
        return new ProposalWrite.Listed(new AiProposalPageView(
            [.. rows.Select(row => Summarise(row, authors, KeyOf(row, keys)))],
            effectivePage,
            effectiveSize,
            await matching.LongCountAsync(cancellationToken)));
    }

    public async Task<ProposalWrite> FindAsync(Guid userId, Guid projectId, Guid proposalId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return new ProposalWrite.NotFound();
        }

        var row = await db.Set<AiProposal>().AsNoTracking().FirstOrDefaultAsync(found => found.Id == proposalId && found.ProjectId == projectId, cancellationToken);
        return row is null ? new ProposalWrite.NotFound() : new ProposalWrite.Found(await RenderAsync(row, cancellationToken));
    }

    /// <summary>One stored proposal rendered, for the decision service: it must answer with the shape this surface serves.</summary>
    public async Task<AiProposalView> RenderAsync(AiProposal row, CancellationToken cancellationToken)
    {
        var people = await owners.ResolveAsync(CompanyId, [.. new[] { row.CreatedBy, row.DecidedBy ?? row.CreatedBy }.Distinct()], cancellationToken);
        var accepted = row.AcceptedCaseId is { } acceptedId
            ? await CaseDetailService.LiveInProjectAsync(db, row.ProjectId, acceptedId, cancellationToken)
            : null;
        var keys = await issues.KeysAsync(row.IssueId is { } issueId ? [issueId] : [], cancellationToken);
        return new AiProposalView(
            row.Id,
            row.ProjectId,
            row.SuiteId,
            row.Title,
            Parse(row.Payload),
            row.Verdict,
            row.VerdictSource,
            ClaimsOf(row),
            Parse(row.Grounding),
            row.Status,
            Wire.Instant(row.CreatedAt),
            people[row.CreatedBy],
            row.CreatedTokenId is not null,
            Wire.Instant(row.DecidedAt),
            people[row.DecidedBy],
            row.DecisionNote,
            // Null once the case is deleted: the proposal stays ACCEPTED and stops offering a link to a case that is gone.
            accepted is null ? null : new AcceptedCaseView(accepted.Id, accepted.Key),
            KeyOf(row, keys),
            row.Reason);
    }

    /// <summary>The case an accepted proposal became, as the case endpoints serve it — or null if it has since been deleted.</summary>
    public async Task<CaseView?> RenderAcceptedCaseAsync(AiProposal row, CancellationToken cancellationToken) =>
        row.AcceptedCaseId is { } acceptedId && await CaseDetailService.LiveInProjectAsync(db, row.ProjectId, acceptedId, cancellationToken) is { } created
            ? await renderer.RenderAsync(CompanyId, row.ProjectId, created, await LiveSuites.OfProjectAsync(db, row.ProjectId, cancellationToken), cancellationToken)
            : null;

    /// <summary>The claims a proposal filed: never null, and empty for one that made none. An unreadable column is empty too, so a reviewer who cannot see a claim can still reject the proposal.</summary>
    public static IReadOnlyList<ProposalClaim> ClaimsOf(AiProposal row)
    {
        if (row.Verifies is null)
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<ProposalClaim>>(row.Verifies, TcmsJson.Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task<ProposalWrite> StoreAsync(
        Guid userId, Guid projectId, AiProposalBody? request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is not null)
        {
            if (idempotencyKey.Length > ProposalFiling.MaxIdempotencyKey)
            {
                return Invalid("Idempotency-Key", $"Send a key of at most {ProposalFiling.MaxIdempotencyKey} characters.");
            }

            if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
            {
                return replay;
            }
        }

        var errors = ProposalFiling.Validate(request);
        if (errors.Count > 0)
        {
            return new ProposalWrite.Invalid(errors);
        }

        var accepted = request!;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var testCase = accepted.TestCase!;
        ProposalIssue? issue = null;
        if (accepted.IssueKey is { } issueKey)
        {
            issue = await issues.LockAsync(projectId, issueKey, cancellationToken);
            if (issue is null)
            {
                return Invalid("issueKey", "Name an issue of this project by its key.");
            }

            if (await StoppedForIssueAsync(projectId, issue.Id, testCase.Title!, idempotencyKey, cancellationToken) is { } stopped)
            {
                return stopped;
            }

            testCase = ProposalFiling.WithArea(
                testCase, issue.AreaId, ClassificationVocabulary.Of(await classification.VocabularyAsync(projectId, cancellationToken)));
        }

        var payload = JsonSerializer.Serialize(testCase, TcmsJson.Options);
        if (System.Text.Encoding.UTF8.GetByteCount(payload) > ProposalFiling.MaxPayloadBytes)
        {
            return Invalid("testCase", "This proposal is too large to file. Send fewer steps.");
        }

        var claims = ProposalFiling.ClaimsOf(accepted);
        var now = time.GetUtcNow();
        var filed = AiProposal.File(
            ids.NewId(),
            CompanyId,
            projectId,
            accepted.TestCase!.SuiteId,
            payload,
            accepted.TestCase.Title!.Trim(),
            accepted.Verdict is { } verdict ? WireOf(verdict) : null,
            accepted.Grounding is { ValueKind: not JsonValueKind.Null } grounding ? grounding.GetRawText() : null,
            claims.Count == 0 ? null : JsonSerializer.Serialize(claims, TcmsJson.Options),
            userId,
            token.Token?.TokenId,
            idempotencyKey,
            issue?.Id,
            accepted.Reason?.Trim(),
            now);

        db.Add(filed);
        // The title and the verdict source, not the payload: the row holds the whole proposal and this table has different retention. The source
        // is here because it is the fact an auditor looks for, and it is derived rather than sent.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, "ai_proposal.filed", "ai_proposal", [filed.Id],
            new JsonObject { ["title"] = filed.Title, ["verdictSource"] = filed.VerdictSource }.ToJsonString(), now));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey!, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its proposal is not readable.");
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProposalWrite.Filed(await RenderAsync(filed, cancellationToken));
    }

    /// <summary>
    /// What stops <paramref name="title"/> being filed for the locked issue, or null. The replay is looked for again: a retry that
    /// waited on the lock behind its own first attempt has a proposal now, and is not a repeated title.
    /// </summary>
    private async Task<ProposalWrite?> StoppedForIssueAsync(
        Guid projectId, Guid issueId, string title, string? idempotencyKey, CancellationToken cancellationToken)
    {
        if (idempotencyKey is not null && await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
        {
            return replay;
        }

        var standing = await db.Set<AiProposal>().AsNoTracking()
            .Where(row => row.IssueId == issueId && (row.Status == AiProposal.Pending || row.Status == AiProposal.Rejected))
            .Select(row => new ProposalStanding(row.Title, row.Status))
            .ToListAsync(cancellationToken);
        var refusal = ProposalFiling.Refusal(title, standing);
        if (refusal is not null)
        {
            LogRefused(issueId, projectId, refusal.Name);
        }

        return refusal;
    }

    private static string? KeyOf(AiProposal row, IReadOnlyDictionary<Guid, string> keys) =>
        row.IssueId is { } issueId ? keys.GetValueOrDefault(issueId) : null;

    private async Task<ProposalWrite.Replayed?> ReplayOfAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken) =>
        await db.Set<AiProposal>().AsNoTracking().FirstOrDefaultAsync(
            row => row.ProjectId == projectId && row.CreatedIdempotencyKey == idempotencyKey, cancellationToken) is { } already
            ? new ProposalWrite.Replayed(await RenderAsync(already, cancellationToken))
            : null;

    private AiProposalSummaryView Summarise(AiProposal row, CaseOwners.PeopleIndex authors, string? issueKey) =>
        new(
            row.Id,
            row.Title,
            row.SuiteId,
            row.Verdict,
            row.VerdictSource,
            row.Status,
            Wire.Instant(row.CreatedAt),
            authors[row.CreatedBy],
            row.CreatedTokenId is not null,
            StepCount(row),
            issueKey,
            row.Reason);

    /// <summary>
    /// Read off the stored payload, not a column: it is derivable from a write-once payload, and a stored count is a second fact that can disagree
    /// with the first. A payload that cannot be read counts as zero, since the queue must render the row a reviewer most needs to reject.
    /// </summary>
    private static int StepCount(AiProposal row) => Parse(row.Payload)?["steps"] is JsonArray steps ? steps.Count : 0;

    private static JsonNode? Parse(string? stored)
    {
        if (stored is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(stored);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string WireOf(Http.Contract.ProposalVerdict verdict) => verdict.ToString();

    private static ProposalWrite.Invalid Invalid(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });

    [LoggerMessage(LogLevel.Information, "Proposal for issue {IssueId} of project {ProjectId} refused: {Refusal}")]
    private partial void LogRefused(Guid issueId, Guid projectId, string refusal);
}
