using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Identity;

/// <summary>
/// Who works on a project — the Java <c>ProjectMembershipService</c> and, as the one path to that answer, the
/// <see cref="IProjectMemberDirectory"/> port <c>Tcms.Project</c> declares (the Java <c>IdentityProjectMemberDirectory</c>).
/// A member is an ACTIVE member of the scope's company who can view the project, through any grant — direct, a team's or
/// company-wide — resolved by the evaluator; an invitee is no candidate however they are granted.
/// </summary>
internal sealed class ProjectMembershipService(
    TcmsDbContext db, IProjectAccess access, AdminDirectory directory, ICompanyContext companyContext) : IProjectMemberDirectory
{
    /// <summary>
    /// The members, behind the project read gate: null — a bodiless 404 — when the project is absent, another company's
    /// or one the caller cannot see, alike (§6t). Costs <c>project:read</c> and nothing more.
    /// </summary>
    public async Task<IReadOnlyList<UserRef>?> MembersOfAsync(Guid callerId, Guid projectId, CancellationToken cancellationToken) =>
        await db.Set<ProjectEntity>().AnyAsync(project => project.Id == projectId, cancellationToken)
        && await access.CanViewAsync(callerId, projectId, cancellationToken)
            ? await MembersOfAsync(projectId, cancellationToken)
            : null;

    /// <summary>The members by display name without case; ungated — for a caller that has gated already.</summary>
    public async Task<IReadOnlyList<UserRef>> MembersOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var people = await directory.PeopleByIdAsync(cancellationToken);
        var members = new List<UserRef>();
        foreach (var userId in await ActiveMemberIdsAsync(cancellationToken))
        {
            if (people.TryGetValue(userId, out var person) && await access.CanViewAsync(userId, projectId, cancellationToken))
            {
                members.Add(person);
            }
        }

        return members.OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private Task<List<Guid>> ActiveMemberIdsAsync(CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        return db.Set<CompanyMembership>()
            .AsNoTracking()
            .Where(membership => membership.CompanyId == companyId && membership.Status == MembershipStatus.Active)
            .Select(membership => membership.UserId)
            .ToListAsync(cancellationToken);
    }
}
