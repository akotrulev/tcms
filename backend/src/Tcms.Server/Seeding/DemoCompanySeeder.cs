using Tcms.Http.Contract;
using Tcms.Identity;
using Tcms.Project;
using Tcms.Provisioning;

namespace Tcms.Server.Seeding;

/// <summary>
/// One company's administrator, projects, people, teams and content (the Java <c>DemoDataSeeder.seedCompany</c>). The scope is
/// entered in that company.
/// </summary>
/// <remarks>
/// <para>Every person is created by being invited and redeeming the invitation: a person assembled around that path is one the
/// sign-in screen may or may not accept. An administrator with no new link is reissued one, as every other person is: a redeemed
/// administrator gets none and keeps their password, and one whose first seed died before redeeming (a relay that refused the
/// invitation mail, the lab on 2026-12-20) is activated rather than left pending, which refused every later write.</para>
/// <para>A project is created with no client, which the billing seed attaches, and archived only after its content, because an
/// archived project refuses writes.</para>
/// </remarks>
public sealed class DemoCompanySeeder(
    IDemoStore store,
    IProjectWriteService projects,
    IMembershipInviteService membershipInvites,
    IInvitationService invitations,
    IRoleGrantService roleGrants,
    ITeamWriteService teams,
    IDemoProjectSeeder content)
{
    private const string Quality = "Quality Engineering";
    private const string Squad = "Storefront Squad";

    public async Task SeedAsync(
        DemoSeedPlan.CompanySpec spec,
        ProvisionCompanyResult provisioned,
        bool force,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        var adminId = provisioned.AdminUserId;

        if (provisioned.InvitationLink is { } link && SecretIn(link) is { } secret)
        {
            await RedeemAsync(secret, spec.AdminEmail, report, cancellationToken);
        }
        else
        {
            await ActivateAsync(provisioned.CompanyId, adminId, adminId, spec.AdminEmail, report, cancellationToken);
        }

        report.Credential(spec.AdminEmail, "Company Admin", spec.DisplayName);

        var peopleIds = await PeopleAsync(spec, provisioned, report, cancellationToken);
        var projectIds = await ProjectsAsync(spec, adminId, peopleIds, report, label, cancellationToken);
        await GrantsAsync(spec, adminId, peopleIds, projectIds, report, label, cancellationToken);
        await TeamsAsync(adminId, peopleIds, report, label, cancellationToken);
        await ContentAsync(spec, provisioned, projectIds, peopleIds, force, report, label, cancellationToken);

        await ArchiveAsync(spec, adminId, projectIds, report, label, cancellationToken);
    }

    private async Task ContentAsync(
        DemoSeedPlan.CompanySpec spec,
        ProvisionCompanyResult provisioned,
        Dictionary<string, Guid> projectIds,
        Dictionary<string, Guid> peopleIds,
        bool force,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        foreach (var project in spec.Projects)
        {
            if (!projectIds.TryGetValue(project.Key, out var projectId))
            {
                continue;
            }

            store.Forget();
            var cast = new DemoCast(provisioned.CompanyId, provisioned.AdminUserId, AuthorsFor(spec, peopleIds, project.Key));
            await content.SeedAsync(cast, project, projectId, force, report, label, cancellationToken);
        }
    }

    /// <summary>
    /// Each project is created with the plan's Manager for it as its first Manager, so the admin is Manager of none. With
    /// nobody to name, because the invitation was refused, the admin is.
    /// </summary>
    private async Task<Dictionary<string, Guid>> ProjectsAsync(
        DemoSeedPlan.CompanySpec spec,
        Guid adminId,
        Dictionary<string, Guid> peopleIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var project in spec.Projects)
        {
            if (await store.ProjectIdByKeyAsync(project.Key, cancellationToken) is { } id)
            {
                ids[project.Key] = id;
                continue;
            }

            var outcome = await projects.CreateAsync(
                adminId,
                new ProjectBody(
                    project.Key, project.Name, project.Description, null, null, FirstManagerOf(spec, peopleIds, project.Key)),
                cancellationToken);
            if (outcome is ProjectWrite.Created created)
            {
                ids[project.Key] = created.View.Id;
                report.Line(label, $"project {project.Key} — {project.Name}");
            }
            else
            {
                report.Refusal(DemoElement.Project, $"project {project.Key} was refused: {outcome.GetType().Name}");
            }
        }

        return ids;
    }

    /// <summary>Those the plan grants the project, plus everyone whose grant is company-wide: the rest author as the admin.</summary>
    private static Dictionary<string, Guid> AuthorsFor(
        DemoSeedPlan.CompanySpec spec, Dictionary<string, Guid> peopleIds, string projectKey) =>
        spec.People
            .Where(person => peopleIds.ContainsKey(person.Email)
                && (person.ProjectKeys.Count == 0 || person.ProjectKeys.Contains(projectKey, StringComparer.Ordinal)))
            .ToDictionary(person => person.Email, person => peopleIds[person.Email], StringComparer.Ordinal);

    private static Guid? FirstManagerOf(
        DemoSeedPlan.CompanySpec spec, Dictionary<string, Guid> peopleIds, string projectKey) =>
        spec.People
            .Where(person => person.RoleName == DemoRoles.Manager && person.ProjectKeys.Contains(projectKey, StringComparer.Ordinal))
            .Select(person => peopleIds.TryGetValue(person.Email, out var id) ? id : (Guid?)null)
            .FirstOrDefault(id => id is not null);

    /// <summary>Invited and activated before the projects exist, so each project can name its first Manager.</summary>
    private async Task<Dictionary<string, Guid>> PeopleAsync(
        DemoSeedPlan.CompanySpec spec,
        ProvisionCompanyResult provisioned,
        DemoSeedReport report,
        CancellationToken cancellationToken)
    {
        var adminId = provisioned.AdminUserId;
        var ids = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (var person in spec.People)
        {
            var invited = await membershipInvites.InviteAsync(
                adminId, new UserInvitationInput(person.DisplayName, person.Email), cancellationToken);
            var userId = invited switch
            {
                MembershipInvite.Invited minted => minted.View.User.Id,
                MembershipInvite.Unchanged unchanged => unchanged.View.User.Id,
                _ => (Guid?)null,
            };
            if (userId is not { } id)
            {
                report.Note($"could not invite {person.Email}: {invited.GetType().Name}");
                continue;
            }

            ids[person.Email] = id;
            await ActivateAsync(provisioned.CompanyId, id, adminId, person.Email, report, cancellationToken);
        }

        return ids;
    }

    /// <summary>Granted after the projects exist: a project grant made against a missing project is a person who sees nothing.</summary>
    private async Task GrantsAsync(
        DemoSeedPlan.CompanySpec spec,
        Guid adminId,
        Dictionary<string, Guid> peopleIds,
        Dictionary<string, Guid> projectIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        foreach (var person in spec.People)
        {
            if (!peopleIds.TryGetValue(person.Email, out var userId))
            {
                continue;
            }

            await GrantAsync(person, userId, adminId, projectIds, report, label, cancellationToken);
            report.Credential(person.Email, person.RoleName, spec.DisplayName);
        }
    }

    /// <summary>
    /// Reissued rather than issued if pending: the invite has just minted a token nobody can read back, and an invited person is
    /// not a member who may write. An active membership is answered with no link, which is the re-run's silent path.
    /// </summary>
    private async Task ActivateAsync(
        Guid companyId, Guid userId, Guid adminId, string email, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var issued = await invitations.ReissueAsync(companyId, userId, adminId, cancellationToken);
        if (issued.AcceptUrl is not { } link)
        {
            return;
        }

        if (SecretIn(link) is not { } secret)
        {
            report.Note($"could not activate {email}: the accept URL carried no token");
            return;
        }

        await RedeemAsync(secret, email, report, cancellationToken);
    }

    private async Task RedeemAsync(string secret, string email, DemoSeedReport report, CancellationToken cancellationToken)
    {
        if (await invitations.AcceptAsync(secret, DemoSeedPlan.Password, cancellationToken) is InvitationAcceptance.Refused refused)
        {
            report.Note($"could not activate {email}: {refused.Reason} — {refused.Detail}");
        }
    }

    /// <summary>The single-use token out of an accept URL, which is the only copy of it.</summary>
    private static string? SecretIn(string acceptUrl)
    {
        const string Parameter = "token=";
        var pair = new Uri(acceptUrl).Query.TrimStart('?').Split('&')
            .FirstOrDefault(candidate => candidate.StartsWith(Parameter, StringComparison.Ordinal));
        return pair is null ? null : Uri.UnescapeDataString(pair[Parameter.Length..]);
    }

    private async Task GrantAsync(
        DemoSeedPlan.Person person,
        Guid userId,
        Guid adminId,
        Dictionary<string, Guid> projectIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        if (DemoRoles.IdByName(person.RoleName) is not { } roleId)
        {
            report.Note($"no built-in role named '{person.RoleName}'");
            return;
        }

        Guid?[] targets = [.. person.ProjectKeys.Where(projectIds.ContainsKey).Select(key => (Guid?)projectIds[key])];
        var scope = targets.Length == 0 ? "company-wide" : "on a project";
        foreach (var projectId in targets.Length == 0 ? [null] : targets)
        {
            var grant = await roleGrants.GrantAsync(
                adminId, new RoleAssignmentInput(projectId, roleId, null, userId), cancellationToken);
            if (grant is RoleGrant.Created)
            {
                report.Line(label, $"{person.DisplayName} — {person.RoleName} {scope}");
            }
            else if (grant is not RoleGrant.Existing)
            {
                report.Note($"could not grant {person.RoleName} to {person.Email}: {grant.GetType().Name}");
            }
        }
    }

    /// <summary>One two-level tree per company: the org chart draws the parent link and nothing else.</summary>
    private async Task TeamsAsync(
        Guid adminId, Dictionary<string, Guid> peopleIds, DemoSeedReport report, string label, CancellationToken cancellationToken)
    {
        var quality = await TeamAsync(
            adminId, new TeamInput("Everyone who writes or runs tests here.", Quality, null), report, cancellationToken);
        if (quality is not { } qualityId)
        {
            return;
        }

        var squad = await TeamAsync(
            adminId,
            new TeamInput("The half of Quality Engineering that owns the web storefront.", Squad, qualityId),
            report,
            cancellationToken);

        foreach (var (email, userId) in peopleIds)
        {
            await teams.PutMemberAsync(adminId, qualityId, userId, Starts(email, "lead@"), cancellationToken);
        }

        if (squad is { } squadId)
        {
            foreach (var (email, userId) in peopleIds.Where(entry => Starts(entry.Key, "engineer@") || Starts(entry.Key, "tester@")))
            {
                await teams.PutMemberAsync(adminId, squadId, userId, Starts(email, "engineer@"), cancellationToken);
            }
        }

        report.Line(label, $"teams — {Quality}, {Squad}");
    }

    private static bool Starts(string email, string prefix) => email.StartsWith(prefix, StringComparison.Ordinal);

    private async Task<Guid?> TeamAsync(
        Guid adminId, TeamInput input, DemoSeedReport report, CancellationToken cancellationToken)
    {
        var outcome = await teams.CreateAsync(adminId, input, cancellationToken);
        if (outcome is TeamWrite.Created created)
        {
            return created.View.Id;
        }

        report.Note($"team '{input.Name}' was not created ({outcome.GetType().Name}) — it most likely already exists.");
        return null;
    }

    private async Task ArchiveAsync(
        DemoSeedPlan.CompanySpec spec,
        Guid adminId,
        Dictionary<string, Guid> projectIds,
        DemoSeedReport report,
        string label,
        CancellationToken cancellationToken)
    {
        foreach (var project in spec.Projects.Where(project => project.Archived))
        {
            if (projectIds.TryGetValue(project.Key, out var id)
                && await projects.SetArchivedAsync(adminId, id, new ProjectArchiveBody(true), cancellationToken)
                    is ProjectWrite.Updated updated)
            {
                report.Line(label, $"project {updated.View.Key} archived");
            }
        }
    }
}
