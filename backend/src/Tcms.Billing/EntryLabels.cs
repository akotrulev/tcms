using Tcms.Project;
using Tcms.Tenancy;
using EntryRow = Tcms.Billing.Persistence.RateCardEntry;

namespace Tcms.Billing;

/// <summary>Resolves the names behind a batch of entries, each lookup once. A person's name is their membership's.</summary>
internal sealed class EntryLabels(IPeopleDirectory people, RoleNames roles, ICompanyContext companyContext)
{
    public async Task<Labels> ForAsync(IReadOnlyCollection<EntryRow> entries, CancellationToken cancellationToken)
    {
        var companyId = companyContext.CompanyId ?? throw new CompanyContextMissingException();
        Guid[] personIds = [.. entries.Select(entry => entry.PersonId).OfType<Guid>().Distinct()];
        var named = personIds.Length == 0
            ? new Dictionary<Guid, Tcms.Http.Contract.UserRef>()
            : await people.ResolveAsync(companyId, personIds, cancellationToken);
        return new Labels(named, await roles.ByIdAsync(cancellationToken));
    }
}
