using Microsoft.EntityFrameworkCore;
using Npgsql;
using Tcms.Execution.Executions;
using Tcms.Execution.Runs;
using Tcms.Http;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using DefectLinkRow = Tcms.Execution.Persistence.DefectLink;

namespace Tcms.Execution.Defects;

/// <summary>
/// Linking a result to a defect in somebody else's tracker, and unlinking it — the Java <c>DefectLinkService</c>. Both writes
/// cost <c>defect:create</c> (there is no <c>defect:delete</c>), with no authorship gate, and a closed run freezes both.
/// </summary>
internal sealed class DefectLinkService(
    TcmsDbContext db,
    ProjectScope scope,
    ExecutionTargets targets,
    ITrackerBindingDirectory bindings,
    ICompanyContext companyContext,
    TimeProvider time,
    IIdGenerator ids) : IDefectLinkService
{
    private const string CreateDefect = "defect:create";
    private const string ExecutionKeyIndex = "defect_link_execution_key_idx";

    private Guid CompanyId => companyContext.CompanyId ?? throw new CompanyContextMissingException();

    public async Task<DefectLinkWrite> LinkAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, DefectLinkBody body, CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new DefectLinkWrite.NotFound();
        }

        // Validation sits behind the gate, so a caller who may not link cannot use it to learn what is linked.
        return await scope.WriteGateAsync(userId, projectId, CreateDefect, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await WriteAsync(userId, target, body, cancellationToken),
            ProjectScope.Gate.Denied => new DefectLinkWrite.Forbidden(),
            _ => new DefectLinkWrite.NotFound(),
        };
    }

    public async Task<DefectLinkWrite> UnlinkAsync(
        Guid userId, Guid projectId, Guid runId, Guid executionId, Guid linkId, CancellationToken cancellationToken)
    {
        if (await targets.ResolveAsync(userId, projectId, runId, executionId, cancellationToken) is not { } target)
        {
            return new DefectLinkWrite.NotFound();
        }

        return await scope.WriteGateAsync(userId, projectId, CreateDefect, cancellationToken) switch
        {
            ProjectScope.Gate.Allowed => await RemoveAsync(target, linkId, cancellationToken),
            ProjectScope.Gate.Denied => new DefectLinkWrite.Forbidden(),
            _ => new DefectLinkWrite.NotFound(),
        };
    }

    private async Task<DefectLinkWrite> WriteAsync(
        Guid userId, ExecutionTarget target, DefectLinkBody body, CancellationToken cancellationToken)
    {
        var (run, execution) = target;
        if (RunLifecycle.IsClosed(run.Status))
        {
            return new DefectLinkWrite.RunClosed();
        }

        var errors = DefectLinkRules.Validate(body);
        if (errors.Count > 0)
        {
            return new DefectLinkWrite.Invalid(errors);
        }

        var externalKey = body.ExternalKey!.Trim();
        var provider = await ProviderOfAsync(bindings, run.ProjectId, body.BindingId, cancellationToken);

        if (await StoredAsync(execution.Id, provider, externalKey, cancellationToken) is { } existing)
        {
            return Already(existing);
        }

        var link = DefectLinkRow.To(
            ids.NewId(), CompanyId, execution.Id, provider, externalKey, body.Url!.Trim(), userId, time.GetUtcNow());
        db.Add(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: ExecutionKeyIndex })
        {
            // A retry, or the outbox backstop, wrote the same defect past the read: answer with the row that is there.
            db.Entry(link).State = EntityState.Detached;
            return Already(await StoredAsync(execution.Id, provider, externalKey, cancellationToken)
                ?? throw new InvalidOperationException("A defect link collided with a row that is not there.", race));
        }

        return new DefectLinkWrite.Linked(DefectLinkViews.Of(link), Created: true);
    }

    /// <summary>
    /// The provider the server establishes, never one the caller asserted. No binding, and a binding the project does not
    /// have, answer alike: nobody verified which tracker this is.
    /// </summary>
    internal static async Task<string> ProviderOfAsync(
        ITrackerBindingDirectory bindings, Guid projectId, Guid? bindingId, CancellationToken cancellationToken) =>
        bindingId is { } named
        && await bindings.ResolveAsync(projectId, named, cancellationToken) is { } target
            ? target.Provider
            : DefectLinkRow.ExternalProvider;

    /// <summary>The stored row is served, not the submitted one: the response describes the record.</summary>
    private static DefectLinkWrite.Linked Already(DefectLinkRow link) => new(DefectLinkViews.Of(link), Created: false);

    /// <summary>Keyed on exactly the columns of <c>defect_link_execution_key_idx</c>.</summary>
    private Task<DefectLinkRow?> StoredAsync(
        Guid executionId, string provider, string externalKey, CancellationToken cancellationToken) =>
        db.Set<DefectLinkRow>().AsNoTracking().SingleOrDefaultAsync(
            link => link.ExecutionId == executionId && link.Provider == provider && link.ExternalKey == externalKey,
            cancellationToken);

    private async Task<DefectLinkWrite> RemoveAsync(ExecutionTarget target, Guid linkId, CancellationToken cancellationToken)
    {
        if (RunLifecycle.IsClosed(target.Run.Status))
        {
            return new DefectLinkWrite.RunClosed();
        }

        // By execution as well as by id: the id alone would unlink a row through another execution's path.
        var link = await db.Set<DefectLinkRow>().SingleOrDefaultAsync(
            row => row.Id == linkId && row.ExecutionId == target.Execution.Id, cancellationToken);
        if (link is null)
        {
            return new DefectLinkWrite.NotFound();
        }

        db.Remove(link);
        await db.SaveChangesAsync(cancellationToken);
        return new DefectLinkWrite.Unlinked();
    }
}
