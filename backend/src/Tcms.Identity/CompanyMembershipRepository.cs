using Microsoft.EntityFrameworkCore;
using Tcms.Identity.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>The Java <c>CompanyMembershipRepository</c>.</summary>
internal sealed class CompanyMembershipRepository(TcmsDbContext db) : ICompanyMembershipRepository
{
    /// <summary>
    /// Through <c>tcms_companies_for_user</c>, which asks each company that holds a membership of the account the ordinary
    /// policed question and restores <c>app.current_company</c> before it returns — RLS stays in force, and no bypass exists.
    /// backend/src/main/java/com/tcms/identity/CompanyMembershipRepository.java:84
    /// </summary>
    public async Task<IReadOnlyList<Guid>> FindCompanyIdsForUserAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Database.SqlQuery<Guid>($"""
            SELECT company_id AS "Value"
              FROM tcms_companies_for_user(CAST({userId} AS uuid))
             ORDER BY accepted_at NULLS LAST, company_id
            """).ToListAsync(cancellationToken);

    public Task<bool> IsActiveMemberAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        db.Set<CompanyMembership>().AnyAsync(
            membership => membership.CompanyId == companyId
                          && membership.UserId == userId
                          && membership.Status == MembershipStatus.Active,
            cancellationToken);

    public async Task<IReadOnlyList<MemberByEmail>> FindByEmailsAsync(
        Guid companyId, IReadOnlyList<string> emails, CancellationToken cancellationToken)
    {
        var addresses = emails.ToArray();
        return await db.Database.SqlQuery<MemberByEmail>($"""
            SELECT m.user_id AS "UserId", u.email AS "Email", m.display_name AS "DisplayName"
              FROM company_membership m
              JOIN app_user u ON u.id = m.user_id
             WHERE m.company_id = {companyId} AND u.email = ANY(CAST({addresses} AS citext[]))
            """).ToListAsync(cancellationToken);
    }
}
