using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Identity.Persistence;
using Tcms.Project;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// The Java <c>IdentityPeopleDirectory</c>: the one place a person's rendered name is resolved — the membership's display
/// name in this company (§6u), else the account's canonical name.
/// </summary>
internal sealed class IdentityPeopleDirectory(TcmsDbContext db) : IPeopleDirectory
{
    public async Task<IReadOnlyDictionary<Guid, UserRef>> ResolveAsync(
        Guid companyId, IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(userIds);
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, UserRef>();
        }

        var displayNames = await db.Set<CompanyMembership>()
            .AsNoTracking()
            .Where(membership => membership.CompanyId == companyId && userIds.Contains(membership.UserId))
            .ToDictionaryAsync(membership => membership.UserId, membership => membership.DisplayName, cancellationToken);
        var accounts = await db.Set<AppUser>()
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new { user.Id, user.Email, user.CanonicalName })
            .ToListAsync(cancellationToken);

        return accounts.ToDictionary(
            account => account.Id,
            account => new UserRef(null, displayNames.GetValueOrDefault(account.Id, account.CanonicalName), account.Email, account.Id));
    }

    public async Task<IReadOnlyList<UserRef>> MembersOfAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var present = await db.Set<CompanyMembership>()
            .AsNoTracking()
            .Where(membership => membership.CompanyId == companyId && membership.Status != MembershipStatus.Removed)
            .Select(membership => membership.UserId)
            .ToListAsync(cancellationToken);
        if (present.Count == 0)
        {
            return [];
        }

        var resolved = await ResolveAsync(companyId, present, cancellationToken);
        return present
            .Where(resolved.ContainsKey)
            .Select(userId => resolved[userId])
            .OrderBy(person => person.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
