using Tcms.Project;
using Tcms.Tenancy;

namespace Tcms.Integration.Notifications;

/// <summary>The names a review notice puts in its sentences; null for nobody, or for somebody who no longer resolves.</summary>
internal sealed class ReviewNotices(IPeopleDirectory people, ITeamDirectory teams, ICompanyContext companyContext)
{
    public async Task<string?> NameOfAsync(Guid? userId, CancellationToken cancellationToken)
    {
        if (userId is not { } id)
        {
            return null;
        }

        var resolved = await people.ResolveAsync(Company(), [id], cancellationToken);
        return resolved.TryGetValue(id, out var person) ? person.DisplayName : null;
    }

    public async Task<string?> TeamNameOfAsync(Guid? teamId, CancellationToken cancellationToken) =>
        teamId is null ? null : (await teams.FindAsync(Company(), teamId, cancellationToken))?.Name;

    private Guid Company() => companyContext.CompanyId ?? throw new CompanyContextMissingException();
}
