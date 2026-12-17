using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Project;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>IdentityProjectMemberDirectory</c>, with the two halves it borrowed inlined until B5 ports their owners:
/// <c>ProjectMembershipService.memberIdsOf</c> (the ACTIVE members of the scope's company who can view the project —
/// an invitee holds no grant and is no candidate) and <c>AdminDirectoryService.peopleById</c> (the membership's name,
/// the account's email, the membership's avatar).
/// </summary>
internal sealed class IdentityProjectMemberDirectory(
    TcmsDbContext db, IProjectAccess access, ICompanyContext companyContext) : IProjectMemberDirectory
{
    public async Task<IReadOnlyList<UserRef>> MembersOfAsync(Guid projectId, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var people = await (
                from membership in db.Set<CompanyMembership>().AsNoTracking()
                join account in db.Set<AppUser>().AsNoTracking() on membership.UserId equals account.Id
                where membership.CompanyId == companyId && membership.Status == MembershipStatus.Active
                select new UserRef(membership.AvatarUrl, membership.DisplayName, account.Email, membership.UserId))
            .ToListAsync(cancellationToken);

        var members = new List<UserRef>();
        foreach (var person in people)
        {
            if (await access.CanViewAsync(person.Id, projectId, cancellationToken))
            {
                members.Add(person);
            }
        }

        return members.OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
