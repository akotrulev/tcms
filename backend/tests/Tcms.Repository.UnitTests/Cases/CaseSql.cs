using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>The SQL a case query becomes, from the real model over a connection nothing opens (<c>ToQueryString</c>).</summary>
internal static class CaseSql
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");

    public static async Task<string> Of(Func<TcmsDbContext, IQueryable<object>> query)
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        return query(scope.ServiceProvider.GetRequiredService<TcmsDbContext>()).ToQueryString();
    }
}
