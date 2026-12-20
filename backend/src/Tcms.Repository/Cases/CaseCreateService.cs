using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Project;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.Cases;

/// <summary>
/// Creating one case — the other half of authoring, and a harder write than editing one (the Java <c>CaseCreateService</c>). It adds a
/// display key (from the counter, never <c>MAX + 1</c>), version 1 written here and not by the first edit, and a retry that must not
/// create a second case.
/// </summary>
/// <remarks>
/// <para>
/// The permission is <c>case:create</c>, not the read key: a create gated like a read would be open to every credential that may only
/// look. Automation Service holds it "quarantine folder only"; that qualifier is not enforced (there is no quarantine
/// folder in the schema, and the role is unreachable through a client), as the Java recorded. Plan 034 D20 (2026-12-20) dropped
/// the qualifier from AC12: a CI credential adds a case to any suite.
/// </para>
/// <para>
/// Validation is <see cref="CaseEdit.Validate"/>, called with what the update path uses less everything that needs a prior case: nothing
/// is stored, so no step id is adoptable and nothing is left alone. Since §200 one rule is more permissive here: a case may be created
/// before anybody has written how to run it, and what comes out is a <c>DRAFT</c>.
/// </para>
/// <para>
/// The counter increment, the row, its content, version 1, the suites' new compositions and the audit row are one transaction: the
/// counter's row lock has to be held until the case that used the number commits.
/// </para>
/// </remarks>
internal sealed class CaseCreateService(
    TcmsDbContext db,
    ProjectScope scope,
    IProjectClassification classification,
    ConditionLibrary library,
    CaseConditions conditions,
    CaseContentWriter content,
    CaseRenderer renderer,
    CaseVersions versions,
    SuiteVersions suiteVersions,
    IDisplayKeys displayKeys,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : ICaseCreateService
{
    private const string CreateCase = "case:create";
    private const string AuditAction = "case.created";
    private const string AuditTarget = "test_case";
    private const string IdempotencyIndex = "test_case_created_idempotency_key_idx";

    /// <summary>The longest <c>Idempotency-Key</c> stored: the column is unbounded and the header is attacker-controlled, so the cap is here.</summary>
    public const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<CaseWrite> CreateAsync(
        Guid userId, Guid projectId, CaseRequest request, string? idempotencyKey, CancellationToken cancellationToken) =>
        CaseWriteTrace.RunAsync("create", CompanyId, userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, CreateCase, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyAsync(userId, projectId, request, idempotencyKey, cancellationToken),
                ProjectScope.Gate.Denied => new CaseWrite.Forbidden(),
                _ => new CaseWrite.NotFound(),
            });

    private async Task<CaseWrite> ApplyAsync(
        Guid userId, Guid projectId, CaseRequest request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var liveSuites = await LiveSuites.OfProjectAsync(db, projectId, cancellationToken);

        // FIRST, before validating anything: a retry of a create that succeeded answers with the case it made even if the payload has since
        // drifted. The client is asking "did my intent land", and a 400 would send it to fix fields on a case that exists.
        if (idempotencyKey is not null)
        {
            if (idempotencyKey.Length > MaxIdempotencyKey)
            {
                return TooLong();
            }

            if (await ReplayOfAsync(projectId, idempotencyKey, liveSuites, cancellationToken) is { } replay)
            {
                return replay;
            }
        }

        var dimensions = await classification.VocabularyAsync(projectId, cancellationToken);
        var vocabulary = ClassificationVocabulary.Of(dimensions);
        var reaching = await conditions.ReachingAtAsync(request.SuiteId, liveSuites, cancellationToken);

        var validated = CaseEdit.Validate(
            request,
            new CaseEditContext(
                liveSuites.Select(suite => suite.Id).ToHashSet(),
                new HashSet<Guid>(),
                vocabulary,
                new HashSet<Guid>(),
                await library.LiveIdsInProjectAsync(projectId, CaseEdit.ReferencedConditionIds(request.Preconditions, request.Postconditions), cancellationToken),
                [],
                [],
                // A create with a suiteId inherits that folder's conditions the moment it exists, so these two are real sets: the case's
                // own clone path carries the source's declines when it lands in the source's own suite.
                reaching.Declinable,
                reaching.All,
                [],
                await CaseRows.TakenAmongAsync(db, CaseEdit.TrimToNull(request.AutomationKey), null, cancellationToken),
                null,
                [],
                CaseEdit.ProcedureRule.Deferred));
        if (validated is CaseEdit.Outcome.Invalid invalid)
        {
            return new CaseWrite.Invalid(invalid.Errors);
        }

        var accepted = (CaseEdit.Outcome.Valid)validated;
        var now = time.GetUtcNow();
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);

        // AFTER validation, so a rejected payload does not burn a key: numbers are not recycled, and a client fixing a blank title
        // would otherwise leave a permanent hole in the company's sequence for every failed attempt.
        var allocated = await displayKeys.AllocateAsync(DisplayKeyEntityType.Case, 1, cancellationToken);
        var created = TestCaseRow.Create(
            ids.NewId(), CompanyId, projectId, allocated.KeyAt(0), allocated.SeqAt(0), accepted.Edit, userId, idempotencyKey, now);
        db.Add(created);
        try
        {
            // Saved before the content so the row exists for test_step.case_id, and so a constraint this class did not validate fails at
            // its cause rather than under the version row written on top of it.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read above: the loser answers with the winner's case.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey!, liveSuites, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its case is not readable.");
        }

        await content.ReconcileAsync(created.Id, accepted.Edit, accepted.Tags, vocabulary, reaching, reaching.All, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        var decision = CaseVersions.Initial(accepted.Edit);
        var view = await renderer.RenderAsync(CompanyId, created, liveSuites, dimensions, cancellationToken);
        versions.Write(created, accepted.Edit, decision, view, userId, now);

        // A new case lands in every suite that files it and every suite whose tag rule its tags match, so each owes a version. No holders
        // read BEFORE: the case did not exist a moment ago, so nothing held it and the empty set is the honest input.
        await suiteVersions.ReconcileAfterCaseWriteAsync(projectId, new HashSet<Guid>(), [created.Id], userId, now, cancellationToken);

        // The key, not the content: the version row holds the whole case, and a second lossier copy of client content belongs in no table with other retention.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, AuditAction, AuditTarget, [created.Id],
            new JsonObject { ["key"] = created.Key, ["versionNo"] = 1 }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        RepositoryTelemetry.CasesWritten.Add(1, new KeyValuePair<string, object?>(RepositoryTelemetry.Operation, "create"));
        return new CaseWrite.Created(view);
    }

    private async Task<CaseWrite.Replayed?> ReplayOfAsync(
        Guid projectId, string idempotencyKey, IReadOnlyList<Persistence.Suite> liveSuites, CancellationToken cancellationToken) =>
        await db.Set<TestCaseRow>().AsNoTracking().FirstOrDefaultAsync(
            found => found.ProjectId == projectId && found.CreatedIdempotencyKey == idempotencyKey, cancellationToken) is { } already
            ? new CaseWrite.Replayed(await renderer.RenderAsync(CompanyId, projectId, already, liveSuites, cancellationToken))
            : null;

    private static CaseWrite.Invalid TooLong() =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
        });
}
