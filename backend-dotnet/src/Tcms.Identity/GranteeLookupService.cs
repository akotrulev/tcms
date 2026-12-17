using Tcms.Http.Contract;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Identity;

/// <summary>
/// Who to ask — the Java <c>GranteeLookupService</c>: at most three people in this company holding a permission, most
/// reachable first, as display names and nothing else. Gated on membership alone, because the caller asking is the one
/// who lacks it. An unknown key and an unheld one are the same answer: nobody here.
/// </summary>
internal sealed class GranteeLookupService(TcmsDbContext db, AdminDirectory directory, ICompanyContext companyContext)
{
    public async Task<GranteeList> GranteesAsync(string permission, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(permission);
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        var holders = await db.GranteesAsync(companyId, permission, cancellationToken);
        if (holders.Count == 0)
        {
            return new GranteeList([], permission);
        }

        var people = await directory.PeopleByIdAsync(cancellationToken);
        return new GranteeList(
            holders
                .Select(holder => people.GetValueOrDefault(holder))
                .OfType<UserRef>()
                .Where(person => !string.IsNullOrEmpty(person.DisplayName))
                .Select(person => new Grantees(person.DisplayName))
                .ToList(),
            permission);
    }
}
