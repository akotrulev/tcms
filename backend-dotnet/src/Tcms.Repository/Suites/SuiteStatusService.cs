using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Http.Telemetry;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ReviewSubjectType = Tcms.Project.ReviewSubjectType;
using SuiteEntity = Tcms.Repository.Persistence.Suite;

namespace Tcms.Repository.Suites;

/// <summary>
/// Moving a suite along §6g's ladder — submit for review, approve, withdraw, deprecate, revive (the Java
/// <c>SuiteStatusService</c>), the first consumer of <c>suite:approve</c>.
/// </summary>
/// <remarks>
/// <para>
/// The permission is read from the row: <see cref="LifecycleLadder.PermissionFor"/> needs <em>both</em> ends of the move and one
/// of them is stored, so a gate that saw only the requested target would let a Test Engineer rescind a lead's approval by asking
/// for <c>DRAFT</c>. The request names one end of an edge whose gate the server computes.
/// </para>
/// <para>
/// The status is parsed before the gate, because the permission cannot be computed without the target — and an unreadable one
/// asks the lower key, <c>suite:manage</c>, so a Viewer is refused before learning the vocabulary while a caller who may gets the
/// field error. No <c>If-Match</c>: the request names an absolute target state, so a repeated call is the same call.
/// </para>
/// </remarks>
internal sealed class SuiteStatusService(
    TcmsDbContext db,
    ProjectScope scope,
    SuiteService tree,
    IReviewLadder reviews,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids) : ISuiteStatusService
{
    private const string AuditTarget = "suite";

    private static readonly LifecycleLadder.Keys Keys = new("suite:manage", "suite:approve");

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<SuiteWrite> SetStatusAsync(
        Guid userId, Guid projectId, Guid suiteId, SuiteStatusBody? request, CancellationToken cancellationToken)
    {
        using var activity = RepositoryTelemetry.Source.StartActivity(RepositoryTelemetry.SuiteWriteSpan);
        activity?.SetTag(RepositoryTelemetry.Operation, "status");
        activity?.SetTag(TelemetryAttributes.CompanyId, CompanyId);
        activity?.SetTag(TelemetryAttributes.ProjectId, projectId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        try
        {
            var outcome = await GatedAsync(userId, projectId, suiteId, Parse(request?.Status), cancellationToken);
            activity?.SetTag(TelemetryAttributes.Outcome, outcome.Name);
            return outcome;
        }
        catch (DbUpdateConcurrencyException)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, "stale");
            return new SuiteWrite.Stale();
        }
        catch (Exception failure)
        {
            activity.Failed(failure);
            throw;
        }
    }

    /// <summary>Null for anything that is not a status — reported as a field error, never thrown.</summary>
    internal static LifecycleStatus? Parse(string? value)
    {
        var name = value?.Trim().ToUpperInvariant();
        return !string.IsNullOrEmpty(name) && Enum.GetNames<LifecycleStatus>().Contains(name, StringComparer.Ordinal)
            ? Enum.Parse<LifecycleStatus>(name)
            : null;
    }

    /// <summary>
    /// The audit verb, by where the suite landed — and by where it came from for the target two acts reach: <c>DRAFT</c> is
    /// withdrawing a submission, rescinding an approval and reviving a retired suite, which are not the same act to a reader.
    /// </summary>
    internal static string ActionFor(LifecycleStatus previous, LifecycleStatus target) => target switch
    {
        LifecycleStatus.IN_REVIEW => "suite.submitted",
        LifecycleStatus.APPROVED => "suite.approved",
        LifecycleStatus.DEPRECATED => "suite.deprecated",
        _ => previous switch
        {
            LifecycleStatus.APPROVED => "suite.unapproved",
            LifecycleStatus.DEPRECATED => "suite.revived",
            _ => "suite.withdrawn",
        },
    };

    private async Task<SuiteWrite> GatedAsync(
        Guid userId, Guid projectId, Guid suiteId, LifecycleStatus? requested, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return new SuiteWrite.NotFound();
        }

        var suite = await db.Set<SuiteEntity>().FirstOrDefaultAsync(
            found => found.Id == suiteId && found.ProjectId == projectId && found.DeletedAt == null, cancellationToken);
        if (suite is null)
        {
            return new SuiteWrite.NotFound();
        }

        var current = ContractEnum.Parse<LifecycleStatus>(suite.LifecycleStatus);
        var permission = requested is { } target ? LifecycleLadder.PermissionFor(current, target, Keys) : Keys.Edit;
        if (!await scope.HoldsAsync(userId, projectId, permission, cancellationToken))
        {
            return new SuiteWrite.Forbidden();
        }

        if (requested is not { } status)
        {
            return new SuiteWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
            {
                ["status"] = ["Choose a status: DRAFT, IN_REVIEW, APPROVED or DEPRECATED."],
            });
        }

        switch (LifecycleLadder.Decide(current, status, "suite"))
        {
            case LifecycleLadder.Decision.Refused refused:
                return new SuiteWrite.Refused(refused.Message);
            case LifecycleLadder.Decision.Unchanged:
                // 200 with the suite and nothing written — no timestamp re-stamped, no audit row: a repeated click must not bury
                // the change that happened.
                return new SuiteWrite.Updated(await tree.ViewOfAsync(projectId, suite.Id, cancellationToken));
            case LifecycleLadder.Decision.Move move:
                // §6g's review policy gets its say AFTER the ladder agrees the move exists and BEFORE anything is written, so a
                // move the ladder does not have is refused as such and the two refusals never describe each other's problem.
                return await reviews.RefusesAsync(
                        projectId, ReviewSubjectType.Suite, suite.Id, LifecycleLadder.StandingOf(move.Target), userId, cancellationToken)
                    is { } policy
                    ? new SuiteWrite.Refused(policy)
                    : await MoveAsync(userId, projectId, suite, current, move.Target, cancellationToken);
            default:
                throw new InvalidOperationException("Unmapped ladder decision.");
        }
    }

    private async Task<SuiteWrite> MoveAsync(
        Guid userId, Guid projectId, SuiteEntity suite, LifecycleStatus previous, LifecycleStatus target, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        suite.ApplyStatus(target.ToString(), userId, now);
        await db.SaveChangesAsync(cancellationToken);

        // Inside this transaction, so the folder's status and the record of who reviewed it commit together. The version pinned
        // is the suite's current one — its composition, what an auditor needs back — and it stays the version standing BEFORE this
        // transition because applying a status mints none.
        await reviews.MovedAsync(
            projectId, ReviewSubjectType.Suite, suite.Id, suite.CurrentVersionNo, LifecycleLadder.StandingOf(target), userId, now, cancellationToken);

        // Both ends of the move: "suite.approved" alone does not say which state it replaced, and a suite approved, returned to
        // draft and approved again is three events whose order is readable only if each carries where it came from.
        db.Add(AuditEventEntity.Record(
            ids.NewId(), CompanyId, projectId, userId, token.Token?.TokenId, ActionFor(previous, target), AuditTarget, [suite.Id],
            new JsonObject { ["key"] = suite.Key, ["from"] = previous.ToString(), ["to"] = target.ToString() }.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        var view = await tree.ViewOfAsync(projectId, suite.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new SuiteWrite.Updated(view);
    }
}
