using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;
using ProjectEntity = Tcms.Project.Persistence.Project;
using ProjectSettingsEntity = Tcms.Project.Persistence.ProjectSettings;

namespace Tcms.Project;

/// <summary>
/// Creating a project, and the two writes to the project row itself: archive and colour — the Java
/// <c>ProjectCreateService</c>, <c>ProjectArchiveService</c> and <c>ProjectColorService</c>. Each is gated before its payload
/// is judged, audited when it changes something, and answered by <see cref="ProjectService"/>'s one assembler.
/// </summary>
internal sealed partial class ProjectWriteService(
    TcmsDbContext db,
    ProjectGate gate,
    ProjectService projects,
    IClientDirectory clients,
    ICompanyModules modules,
    IProjectManagers managers,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<ProjectWriteService> logger) : IProjectWriteService
{
    private const string CreateProject = "project:create";
    private const string ProjectSettings = "project:settings";
    private const string AuditTarget = "project";
    private const string KeyConstraint = "uq_project_key";

    /// <summary>
    /// Creates a project in the session's company — never one a body names — with its defaults
    /// (<c>tcms_seed_project_defaults</c>: dimensions, statuses, configuration, doc space, the issue-key counter, the issue
    /// workflow), its settings row and its first Manager's grant, in one transaction (plan 034). The first Manager is the one
    /// the body names, else the creator; a creator who is no member of the company (an Instance Admin) and names nobody
    /// leaves the project with none (plan 034 D28).
    /// </summary>
    public async Task<ProjectWrite> CreateAsync(Guid userId, ProjectBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        using var activity = ProjectTelemetry.Source.StartActivity(ProjectTelemetry.CreateSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var outcome = await CreateGatedAsync(companyId, userId, body, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, OutcomeName(outcome));
        if (outcome is ProjectWrite.Created created)
        {
            activity?.SetTag(TelemetryAttributes.ProjectId, created.View.Id);
            LogCreated(created.View.Id, companyId);
        }

        return outcome;
    }

    /// <summary>
    /// Retires the project or brings it back (<c>project:settings</c>). The body names the target state, so a repeat is a
    /// no-op that re-dates nothing and audits nothing. Archiving is a mark, not a lock.
    /// </summary>
    public async Task<ProjectWrite> SetArchivedAsync(
        Guid userId, Guid projectId, ProjectArchiveBody? body, CancellationToken cancellationToken)
    {
        if (body?.Archived is not { } archived)
        {
            return Invalid("archived", "Say whether the project should be archived: true or false.");
        }

        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                if (project.IsArchived != archived)
                {
                    var now = time.GetUtcNow();
                    if (archived)
                    {
                        project.Archive(now);
                    }
                    else
                    {
                        project.Unarchive();
                    }

                    db.Add(Audit(
                        userId,
                        project,
                        archived ? "project.archived" : "project.unarchived",
                        new JsonObject { ["key"] = project.Key, ["archived"] = archived },
                        now));
                    await db.SaveChangesAsync(cancellationToken);
                    LogArchived(project.Id, archived);
                }

                return new ProjectWrite.Updated(await projects.ViewOfChangedAsync(project, userId, cancellationToken));
            case GateResult.Denied:
                return new ProjectWrite.Forbidden();
            default:
                return new ProjectWrite.NotFound();
        }
    }

    /// <summary>Sets the key chip's colour (<c>project:settings</c>) to one of the eight tokens; an unchanged colour writes nothing.</summary>
    public async Task<ProjectWrite> SetColorAsync(
        Guid userId, Guid projectId, ProjectColorBody? body, CancellationToken cancellationToken)
    {
        if (body?.Color is not { } color || !ProjectEntity.Colors.Contains(color))
        {
            return Invalid("color", "Choose one of the project colours.");
        }

        switch (await gate.WriteGrantedAsync(userId, projectId, ProjectSettings, cancellationToken))
        {
            case GateResult.Allowed { Project: var project }:
                if (!string.Equals(project.Color, color, StringComparison.Ordinal))
                {
                    project.Recolor(color);
                    db.Add(Audit(
                        userId, project, "project.recolored", new JsonObject { ["key"] = project.Key, ["color"] = color },
                        time.GetUtcNow()));
                    await db.SaveChangesAsync(cancellationToken);
                }

                return new ProjectWrite.Updated(await projects.ViewOfChangedAsync(project, userId, cancellationToken));
            case GateResult.Denied:
                return new ProjectWrite.Forbidden();
            default:
                return new ProjectWrite.NotFound();
        }
    }

    private async Task<ProjectWrite> CreateGatedAsync(
        Guid companyId, Guid userId, ProjectBody body, CancellationToken cancellationToken)
    {
        if (body.ClientId is not null && !await modules.IsOnAsync(CompanyModule.Clients, cancellationToken))
        {
            return new ProjectWrite.ClientsOff();
        }

        if (!await gate.HoldsInCompanyAsync(userId, CreateProject, cancellationToken))
        {
            return new ProjectWrite.Forbidden();
        }

        var submittedKey = body.Key?.Trim();
        var keyTaken = submittedKey is not null
            && await db.Set<ProjectEntity>().AnyAsync(project => project.Key == submittedKey, cancellationToken);
        var clientUnknown = body.ClientId is { } clientId && !await clients.ExistsInCompanyAsync(clientId, cancellationToken);
        var managerUnknown = body.FirstManagerId is { } named && !await managers.MayBeFirstManagerAsync(named, cancellationToken);
        var validated = ProjectEdit.ValidateCreate(body, keyTaken, clientUnknown, managerUnknown);
        if (validated is ProjectEdit.Outcome.Invalid invalid)
        {
            return new ProjectWrite.Invalid(invalid.Errors);
        }

        var edit = ((ProjectEdit.Outcome.Valid)validated).Edit;
        var now = time.GetUtcNow();
        var project = ProjectEntity.Create(ids.NewId(), companyId, edit.Key, edit.Name, edit.Description, now);
        project.AttachClient(edit.ClientId);
        if (edit.Color is not null)
        {
            project.Recolor(edit.Color);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        db.Add(project);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException race) when (race.InnerException is PostgresException { ConstraintName: KeyConstraint })
        {
            return Invalid("key", ProjectEdit.TakenKey);
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT tcms_seed_project_defaults({companyId}, {project.Id})", cancellationToken);
        if (!await db.Set<ProjectSettingsEntity>().AnyAsync(settings => settings.ProjectId == project.Id, cancellationToken))
        {
            db.Add(ProjectSettingsEntity.Initial(companyId, project.Id, now));
        }

        db.Add(Audit(userId, project, "project.created", new JsonObject { ["key"] = edit.Key, ["name"] = edit.Name }, now));
        await db.SaveChangesAsync(cancellationToken);
        if (body.FirstManagerId is { } chosen)
        {
            await managers.GrantFirstManagerAsync(project.Id, chosen, userId, cancellationToken);
        }
        else if (await managers.MayBeFirstManagerAsync(userId, cancellationToken))
        {
            await managers.GrantFirstManagerAsync(project.Id, userId, userId, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new ProjectWrite.Created(await projects.ViewOfCreatedAsync(project, userId, cancellationToken));
    }

    private AuditEventEntity Audit(Guid userId, ProjectEntity project, string action, JsonObject changes, DateTimeOffset now) =>
        AuditEventEntity.Record(
            ids.NewId(), project.CompanyId, project.Id, userId, token.Token?.TokenId, action, AuditTarget, [project.Id],
            changes.ToJsonString(), now);

    private static ProjectWrite.Invalid Invalid(string field, string message) =>
        new(new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { [field] = [message] });

    private static string OutcomeName(ProjectWrite outcome) => outcome switch
    {
        ProjectWrite.Created => "created",
        ProjectWrite.Invalid => "invalid",
        ProjectWrite.Forbidden => "forbidden",
        ProjectWrite.ClientsOff => "module_off",
        _ => throw new UnreachableException($"A create answered {outcome.GetType().Name}."),
    };

    [LoggerMessage(Level = LogLevel.Information, Message = "Project {ProjectId} created in company {CompanyId}")]
    private partial void LogCreated(Guid projectId, Guid companyId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Project {ProjectId} archived set to {Archived}")]
    private partial void LogArchived(Guid projectId, bool archived);
}
