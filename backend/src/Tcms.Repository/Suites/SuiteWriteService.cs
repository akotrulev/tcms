using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Repository.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using SuiteEntity = Tcms.Repository.Persistence.Suite;
using SuiteView = Tcms.Http.Contract.Suite;

namespace Tcms.Repository.Suites;

/// <summary>
/// Creating, renaming and deleting suites — <strong>the writes that make a provisioned company usable</strong> (the Java
/// <c>SuiteWriteService</c>). Nothing seeds a folder, deliberately, and a case requires one.
/// </summary>
/// <remarks>
/// <para>
/// Two permissions, since the roles spec §6b: <c>suite:manage</c> creates and renames, <c>suite:delete</c> removes. V52 gave
/// both to Test Engineer and above, but the <em>split</em> stays: two keys mean two audit trails and a company can arrange them.
/// </para>
/// <para>
/// A delete is refused while FILED cases remain and says how many; cascading would unmake a pile of work with no preview.
/// The two arms that only <em>claim</em> a case do not block: deleting loses a claim, never the case.
/// </para>
/// <para>
/// A create commits together the counter increment (its row lock is held until the row that used the number commits), the
/// row, its membership, its conditions, its v1 composition and the audit row. Conditions ride on both writes: a suite's
/// conditions are its content as its tag rules are, and a separate endpoint would argue a second <c>If-Match</c>.
/// </para>
/// </remarks>
internal sealed class SuiteWriteService(
    TcmsDbContext db,
    ProjectScope scope,
    SuiteService tree,
    SuiteVersions versions,
    SuiteMembershipWriter membership,
    SuiteConditions conditions,
    ConditionLibrary library,
    IDisplayKeys displayKeys,
    IReviewLadder reviews,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : ISuiteWriteService
{
    private const string ManageSuite = "suite:manage";
    private const string DeleteSuite = "suite:delete";
    private const string AuditTarget = "suite";
    private const string IdempotencyIndex = "suite_created_idempotency_key_idx";

    /// <summary>The longest <c>Idempotency-Key</c> stored: the case create's cap, kept equal by a computed check in the Java.</summary>
    public const int MaxIdempotencyKey = 200;

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public Task<SuiteWrite> CreateAsync(
        Guid userId, Guid projectId, SuiteBody request, string? idempotencyKey, CancellationToken cancellationToken) =>
        Traced("create", userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, ManageSuite, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyCreateAsync(userId, projectId, request, idempotencyKey, cancellationToken),
                ProjectScope.Gate.Denied => new SuiteWrite.Forbidden(),
                _ => new SuiteWrite.NotFound(),
            });

    /// <param name="expectedVersion">The <c>If-Match</c> the client sent, or null for last-write-wins.</param>
    public Task<SuiteWrite> RenameAsync(
        Guid userId, Guid projectId, Guid suiteId, SuiteBody request, long? expectedVersion, CancellationToken cancellationToken) =>
        Traced("rename", userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, ManageSuite, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyRenameAsync(userId, projectId, suiteId, request, expectedVersion, cancellationToken),
                ProjectScope.Gate.Denied => new SuiteWrite.Forbidden(),
                _ => new SuiteWrite.NotFound(),
            });

    public Task<SuiteWrite> DeleteAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        Traced("delete", userId, projectId, async () =>
            await scope.WriteGateAsync(userId, projectId, DeleteSuite, cancellationToken) switch
            {
                ProjectScope.Gate.Allowed => await ApplyDeleteAsync(userId, projectId, suiteId, cancellationToken),
                ProjectScope.Gate.Denied => new SuiteWrite.Forbidden(),
                _ => new SuiteWrite.NotFound(),
            });

    private async Task<SuiteWrite> ApplyCreateAsync(
        Guid userId, Guid projectId, SuiteBody request, string? idempotencyKey, CancellationToken cancellationToken)
    {
        // FIRST, before validating anything: a retry of a create that succeeded answers with the suite it made even if the
        // payload has since drifted, because the client is asking "did my intent land" and a 400 would send it to fix fields
        // on a suite that exists.
        if (idempotencyKey is not null)
        {
            if (idempotencyKey.Length > MaxIdempotencyKey)
            {
                return TooLong();
            }

            if (await ReplayOfAsync(projectId, idempotencyKey, cancellationToken) is { } replay)
            {
                return replay;
            }
        }

        var validated = SuiteEdit.Validate(
            request,
            await LiveCaseIdsAsync(projectId, request, cancellationToken),
            await library.LiveIdsInProjectAsync(projectId, SuiteEdit.ReferencedConditionIds(request), cancellationToken),
            [],
            []);
        if (validated is SuiteEdit.Outcome.Invalid invalid)
        {
            return new SuiteWrite.Invalid(invalid.Errors);
        }

        var edit = ((SuiteEdit.Outcome.Valid)validated).Edit;
        var companyId = CompanyId;
        var now = time.GetUtcNow();
        await using var transaction = await WriteTransaction.BeginAsync(db, cancellationToken);

        // AFTER validation, so a rejected payload does not burn a number: the counter only moves forward.
        var allocated = await displayKeys.AllocateAsync(DisplayKeyEntityType.Suite, 1, cancellationToken);
        var created = SuiteEntity.Create(
            ids.NewId(), companyId, projectId, allocated.KeyAt(0), allocated.SeqAt(0), edit.Name, edit.Description, userId, idempotencyKey, now);
        db.Add(created);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: IdempotencyIndex })
        {
            // Two requests of one intent raced past the read above: the loser answers with the winner's suite.
            await transaction.RollbackAsync(cancellationToken);
            db.ChangeTracker.Clear();
            return await ReplayOfAsync(projectId, idempotencyKey!, cancellationToken)
                ?? throw new InvalidOperationException("The idempotency key collided and its suite is not readable.");
        }

        await membership.ReconcileAsync(created.Id, edit.TagRules, edit.CaseIds, companyId, userId, now, cancellationToken);
        await conditions.ReconcileAsync(created.Id, edit.PreconditionIds, edit.PostconditionIds, companyId, cancellationToken);
        await versions.WriteInitialAsync(created, projectId, userId, now, cancellationToken);
        db.Add(Audit(projectId, userId, "suite.created", created, now));
        await db.SaveChangesAsync(cancellationToken);
        var view = await tree.ViewOfAsync(projectId, created.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SuiteWrite.Created(view);
    }

    private async Task<SuiteWrite> ApplyRenameAsync(
        Guid userId, Guid projectId, Guid suiteId, SuiteBody request, long? expectedVersion, CancellationToken cancellationToken)
    {
        if (await FindLiveAsync(projectId, suiteId, cancellationToken) is not { } suite)
        {
            return new SuiteWrite.NotFound();
        }

        // Before validation: a client holding a stale copy is told to reload, not that its name is wrong, because the name it is
        // arguing about is not the current one.
        if (expectedVersion is { } expected && expected != suite.LockVersion)
        {
            return new SuiteWrite.Stale();
        }

        // This project's live library entries for the ids the payload NAMES, plus whatever the suite already attaches — both
        // halves are load-bearing and fail in opposite directions. Only named ids are looked up, so the ordinary rename costs
        // no library query.
        var storedPre = await conditions.LiveAttachedIdsOfAsync(suite.Id, SuiteCondition.Pre, cancellationToken);
        var storedPost = await conditions.LiveAttachedIdsOfAsync(suite.Id, SuiteCondition.Post, cancellationToken);
        var acceptable = new HashSet<Guid>(
            await library.LiveIdsInProjectAsync(projectId, SuiteEdit.ReferencedConditionIds(request), cancellationToken));
        acceptable.UnionWith(storedPre);
        acceptable.UnionWith(storedPost);

        var validated = SuiteEdit.Validate(
            request, await LiveCaseIdsAsync(projectId, request, cancellationToken), acceptable, storedPre, storedPost);
        if (validated is SuiteEdit.Outcome.Invalid invalid)
        {
            return new SuiteWrite.Invalid(invalid.Errors);
        }

        var edit = ((SuiteEdit.Outcome.Valid)validated).Edit;
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // §6g's edit-after-approval rule, RE_REVIEW arm. It covers the suite's OWN edit; a case moved into or out of an approved
        // folder changes its composition and is a case write's business, not this one's.
        var unApproves = suite.LifecycleStatus == nameof(Http.Contract.LifecycleStatus.APPROVED)
            && await reviews.ReReviewOnEditAsync(projectId, ReviewSubjectType.Suite, cancellationToken);
        suite.ApplyEdit(edit.Name, edit.Description, userId, now);
        if (unApproves)
        {
            suite.ApplyStatus(SuiteEntity.Draft, userId, now);
        }

        await db.SaveChangesAsync(cancellationToken);
        await membership.ReconcileAsync(suite.Id, edit.TagRules, edit.CaseIds, CompanyId, userId, now, cancellationToken);
        await conditions.ReconcileAsync(suite.Id, edit.PreconditionIds, edit.PostconditionIds, CompanyId, cancellationToken);

        // Only this suite: its two arms cannot change what any OTHER suite holds. Unconditional rather than gated on "did the
        // payload mention membership": a rename sends null for both lists, this resolves an unchanged composition and writes
        // nothing — the hash answers exactly what asking the payload would answer weakly. No version for a NAME: a version is
        // composition, and bumping on a rename would start the every-edit-bumps-every-ancestor spiral V1 refuses.
        await versions.ReconcileAsync(projectId, [suite.Id], userId, now, cancellationToken);
        db.Add(Audit(projectId, userId, "suite.renamed", suite, now));
        if (unApproves)
        {
            // Its own verb: an approval that ended is what somebody comes looking for.
            db.Add(Audit(projectId, userId, "suite.re_review_required", suite, now));
        }

        await db.SaveChangesAsync(cancellationToken);
        var view = await tree.ViewOfAsync(projectId, suite.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SuiteWrite.Updated(view);
    }

    private async Task<SuiteWrite> ApplyDeleteAsync(Guid userId, Guid projectId, Guid suiteId, CancellationToken cancellationToken)
    {
        // An already-deleted suite is a 404, not a second 204: reporting success for a delete this request did not perform is the
        // same untruth as a 201 on a replayed create.
        if (await FindLiveAsync(projectId, suiteId, cancellationToken) is not { } suite)
        {
            return new SuiteWrite.NotFound();
        }

        // FILED cases only: the other two arms live elsewhere and only appear in this collection.
        var filed = await db.Set<TestCase>().LongCountAsync(found => found.SuiteId == suite.Id && found.DeletedAt == null, cancellationToken);
        if (filed > 0)
        {
            return new SuiteWrite.NotEmpty(filed);
        }

        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        suite.SoftDelete(userId, now);
        db.Add(Audit(projectId, userId, "suite.deleted", suite, now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SuiteWrite.Deleted();
    }

    private Task<SuiteEntity?> FindLiveAsync(Guid projectId, Guid suiteId, CancellationToken cancellationToken) =>
        db.Set<SuiteEntity>().FirstOrDefaultAsync(
            found => found.Id == suiteId && found.ProjectId == projectId && found.DeletedAt == null, cancellationToken);

    /// <summary>The project's live case ids — but only when the request names some: the common write is a rename with no <c>caseIds</c>.</summary>
    private async Task<IReadOnlySet<Guid>> LiveCaseIdsAsync(Guid projectId, SuiteBody request, CancellationToken cancellationToken) =>
        request.CaseIds is not { Count: > 0 }
            ? new HashSet<Guid>()
            : (await db.Set<TestCase>().AsNoTracking()
                .Where(found => found.ProjectId == projectId && found.DeletedAt == null)
                .Select(found => found.Id)
                .ToListAsync(cancellationToken)).ToHashSet();

    private async Task<SuiteWrite.Replayed?> ReplayOfAsync(Guid projectId, string idempotencyKey, CancellationToken cancellationToken) =>
        await db.Set<SuiteEntity>().AsNoTracking().FirstOrDefaultAsync(
            found => found.ProjectId == projectId && found.CreatedIdempotencyKey == idempotencyKey, cancellationToken) is { } already
            ? new SuiteWrite.Replayed(await tree.ViewOfAsync(projectId, already.Id, cancellationToken))
            : null;

    private static SuiteWrite.Invalid TooLong() =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["Idempotency-Key"] = [$"Send a key of at most {MaxIdempotencyKey} characters."],
        });

    /// <summary>
    /// The key and the name, not the whole row: the key is what an audit reader recognises the folder by, and the name is here
    /// because a deleted suite's name is otherwise recoverable only by reading a soft-deleted row.
    /// </summary>
    private AuditEventEntity Audit(Guid projectId, Guid userId, string action, SuiteEntity suite, DateTimeOffset now) =>
        AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, action, AuditTarget, [suite.Id],
            new JsonObject { ["key"] = suite.Key, ["name"] = suite.Name }.ToJsonString(), now);

    private async Task<SuiteWrite> Traced(string operation, Guid userId, Guid projectId, Func<Task<SuiteWrite>> write)
    {
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.SuiteWriteSpan);
        activity?.SetTag(RepositoryTelemetry.Operation, operation);
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await write();
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A write race — someone saved between this request's read and its commit. The transaction has rolled back.
            activity?.SetTag(TelemetryAttributes.Outcome, "stale");
            return new SuiteWrite.Stale();
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }
}
