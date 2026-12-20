using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Provisioning;

/// <summary>
/// The company a slug names, read in an instance scope of its own: <c>company</c> is under no policy, which is what lets a
/// verb resolve the company before there is one to scope to.
/// </summary>
internal sealed class CompanyLookup(ChildScopes scopes)
{
    public Task<Company?> BySlugAsync(string slug, CancellationToken cancellationToken) =>
        scopes.InInstanceAsync(services => services.GetRequiredService<TcmsDbContext>().Set<Company>()
            .AsNoTracking()
            .SingleOrDefaultAsync(company => company.Slug == slug, cancellationToken));
}
