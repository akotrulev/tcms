using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy.Persistence;
using ClientEntity = Tcms.Crm.Persistence.Client;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ProjectView = Tcms.Http.Contract.Project;

namespace Tcms.Crm;

/// <summary>
/// The project side of a client — the settings picker, and the one field that attaches a project to a client. Both cost
/// <c>project:settings</c> and not a <c>client:*</c> key: a Project Manager holds no company-wide one.
/// </summary>
internal sealed class ProjectClientService(TcmsDbContext db, ProjectScope scope, IProjectViews projects) : IProjectClientService
{
    private const string ProjectSettings = "project:settings";

    /// <summary>
    /// The ACTIVE clients by name, and the project's own client whatever its status: a picker that dropped an archived one would
    /// detach the project on the next save.
    /// </summary>
    public async Task<CrmOutcome<IReadOnlyList<ClientRef>>> PickableAsync(
        Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        switch (await scope.GateAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new CrmOutcome<IReadOnlyList<ClientRef>>.Missing();
            case ProjectScope.Gate.Denied:
                return new CrmOutcome<IReadOnlyList<ClientRef>>.Forbidden();
        }

        var options = await db.ActiveClientsAsync(cancellationToken);
        var attached = await db.Set<ProjectEntity>()
            .Where(project => project.Id == projectId)
            .Select(project => project.ClientId)
            .SingleAsync(cancellationToken);
        if (attached is { } clientId && !options.Exists(option => option.Id == clientId))
        {
            options.AddRange(await db.Set<ClientEntity>()
                .Where(client => client.Id == clientId)
                .Select(client => new ClientRef(client.Id, client.Name))
                .ToListAsync(cancellationToken));
        }

        return new CrmOutcome<IReadOnlyList<ClientRef>>.Written(options);
    }

    /// <summary>
    /// Attach, change or (with a null id) detach. <c>fk_project_client</c> is on the id alone and referential integrity ignores RLS,
    /// so the lookup here is the company check (018 D-l). Sending the client the project already has writes nothing.
    /// </summary>
    public async Task<CrmOutcome<ProjectView>> AttachAsync(
        Guid userId, Guid projectId, Guid? clientId, CancellationToken cancellationToken)
    {
        switch (await scope.GateAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case ProjectScope.Gate.Unreachable:
                return new CrmOutcome<ProjectView>.Missing();
            case ProjectScope.Gate.Denied:
                return new CrmOutcome<ProjectView>.Forbidden();
        }

        if (clientId is { } wanted
            && !await db.Set<ClientEntity>().AnyAsync(client => client.Id == wanted, cancellationToken))
        {
            return new CrmOutcome<ProjectView>.Invalid("clientId", "That client does not exist.");
        }

        var project = await db.Set<ProjectEntity>().SingleAsync(row => row.Id == projectId, cancellationToken);
        project.MoveToClient(clientId);
        return await db.TrySaveAsync(cancellationToken)
            ? new CrmOutcome<ProjectView>.Written(await projects.ViewOfChangedAsync(project, userId, cancellationToken))
            : new CrmOutcome<ProjectView>.Stale("project");
    }
}
