using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Repository.Suites;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>
/// The Java <c>SuiteEndpointTest.Conditions.theExclusionLivesInThePredicate</c>, over the SQL the query becomes: an inline
/// attachment (null <c>condition_id</c>) is excluded by the predicate itself, not by a later filter, so no read and no reconcile
/// can reach a row the API cannot show.
/// </summary>
[TestFixture]
public sealed class SuiteConditionQueriesTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid SuiteId = Guid.Parse("0193f000-0000-7000-8000-00000000e001");

    [Test]
    public async Task Should_ExcludeInlineRowsInThePredicateAndOrderByPositionThenId_When_AttachmentsAreRead()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);

        var sql = SuiteConditionQueries
            .LibraryAttachments(scope.ServiceProvider.GetRequiredService<TcmsDbContext>(), [SuiteId])
            .ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("FROM suite_condition"));
            Assert.That(sql, Does.Contain("condition_id IS NOT NULL"));
            Assert.That(sql, Does.Contain("ORDER BY s.position, s.id"));
        });
    }
}
