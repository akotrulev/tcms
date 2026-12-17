using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.UnitTests;

/// <summary>
/// The case and suite review subjects read the live rows of one project, through the company filter, and name the key and
/// the title (a suite's <c>name</c>). The SQL is read back over a never-opened connection; the behaviour against rows is
/// 026's <c>ReviewSubjectDirectoryTests</c> and the review tests, run by category.
/// </summary>
[TestFixture]
public sealed class ReviewSubjectsTests
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid ProjectId = Guid.Parse("0193f000-0000-7000-8000-00000000b001");
    private static readonly Guid SubjectId = Guid.Parse("0193f000-0000-7000-8000-00000000c001");

    [Test]
    public async Task Should_ReadLiveRowsOfTheProjectByCompany_When_ACaseIsDescribed()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = Enter(provider);

        var sql = new CaseReviewSubjects(scope.ServiceProvider.GetRequiredService<TcmsDbContext>()).Live(ProjectId, SubjectId).ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("FROM test_case"));
            Assert.That(sql, Does.Contain("company_id = @ef_filter__CurrentCompanyId"));
            Assert.That(sql, Does.Contain("project_id = @"));
            Assert.That(sql, Does.Contain("deleted_at IS NULL"));
            Assert.That(sql, Does.Contain("SELECT t.key, t.title"));
        });
    }

    [Test]
    public async Task Should_ReadTheNameAsTheTitle_When_ASuiteIsDescribed()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = Enter(provider);

        var sql = new SuiteReviewSubjects(scope.ServiceProvider.GetRequiredService<TcmsDbContext>()).Live(ProjectId, SubjectId).ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("FROM suite"));
            Assert.That(sql, Does.Contain("company_id = @ef_filter__CurrentCompanyId"));
            Assert.That(sql, Does.Contain("deleted_at IS NULL"));
            Assert.That(sql, Does.Contain("s.key, s.name"));
        });
    }

    [Test]
    public async Task Should_ReachTheDatabase_When_ASubjectIsDescribed()
    {
        await using var provider = RepositoryServices.Build();
        await using var scope = Enter(provider);
        var directories = scope.ServiceProvider.GetServices<Tcms.Project.IReviewSubjectDirectory>().ToList();

        foreach (var directory in directories)
        {
            var failure = Assert.ThrowsAsync<InvalidOperationException>(
                () => directory.DescribeAsync(ProjectId, SubjectId, CancellationToken.None));

            Assert.That(failure?.GetBaseException().GetType().Name, Is.EqualTo("SocketException").Or.EqualTo("NpgsqlException"), directory.SubjectType.ToString());
        }
    }

    private static AsyncServiceScope Enter(ServiceProvider provider)
    {
        var scope = provider.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        return scope;
    }
}
