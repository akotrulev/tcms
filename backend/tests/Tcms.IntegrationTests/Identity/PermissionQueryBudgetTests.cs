using System.Net;
using Tcms.IntegrationTests.Acceptance.Home;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// A permission check over many projects, or many people, costs a fixed number of statements: each read is counted with two
/// of them and again with eight. The totals are not pinned, only that they do not grow.
/// </summary>
[TestFixture]
public sealed class PermissionQueryBudgetTests : ApiTest
{
    private Guid company;
    private Guid caller;
    private string session = string.Empty;
    private int projects;

    [SetUp]
    public async Task SeedACaller()
    {
        company = await Seed.NamedCompanyAsync("Budgeted", Cancellation);
        caller = await Seed.ActiveMemberAsync(company, "budget", "B. Udget", Cancellation);
        session = await IssuedSessionAsync(caller, company);
        projects = 0;
    }

    [Test]
    public async Task Should_RunAsManyQueriesForEightProjectsAsForTwo_When_ProjectsAreListed() =>
        await AssertSameQueriesForEightProjectsAsForTwoAsync(async expected =>
            Assert.That((await Api.Projects(session).ListAsync(Cancellation)).Count, Is.EqualTo(expected), "projects"));

    [Test]
    public async Task Should_RunAsManyQueriesForEightProjectsAsForTwo_When_NeedsYouIsRead() =>
        await AssertSameQueriesForEightProjectsAsForTwoAsync(async expected =>
            Assert.That(
                (await new ReleaseNeedsClient(Api, session).GetAsync(null, Cancellation)).Total,
                Is.EqualTo(expected), "one proposed area a project"));

    [Test]
    public async Task Should_RunAsManyQueriesForEightProjectsAsForTwo_When_CasesAreSearchedAcrossProjects() =>
        await AssertSameQueriesForEightProjectsAsForTwoAsync(async expected =>
            Assert.That(
                (await Api.CaseSearch(session).SearchAsync(CaseQuery.Of(("q", "Seeded")), HttpStatusCode.OK, Cancellation)).Total,
                Is.EqualTo(expected), "one case a project"));

    [Test]
    public async Task Should_RunAsManyQueriesForEightProjectsAsForTwo_When_PeopleAreListed()
    {
        await Seed.CompanyGrantAsync(company, RoleIds.CompanyAdmin, caller, Cancellation);

        await AssertSameQueriesForEightProjectsAsForTwoAsync(async _ =>
            Assert.That((await Api.Users(session).ListAsync(Cancellation)).Count, Is.EqualTo(1), "people"));
    }

    [Test]
    public async Task Should_RunAsManyQueriesForEightProjectsAsForTwo_When_TheApprovalQueueIsRead() =>
        await AssertSameQueriesForEightProjectsAsForTwoAsync(async _ =>
            Assert.That(
                await Api.Timesheets(session).QueueAsync(DateOnly.FromDateTime(TargetNow.UtcDateTime), Cancellation),
                Is.Empty, "nobody submitted a week"));

    [Test]
    public async Task Should_RunAsManyQueriesForEightPeopleAsForTwo_When_AProjectsMembersAreListed()
    {
        var project = await Seed.ProjectAsync(company, "MEM", Cancellation);
        await Seed.ProjectGrantAsync(company, RoleIds.Manager, caller, project, Cancellation);
        await MembersAsync(project, 1);
        var two = await QueriesAsync(async () =>
            Assert.That((await Api.Projects(session).MembersAsync(project, Cancellation)).Count, Is.EqualTo(2), "members"));

        await MembersAsync(project, 6);
        var eight = await QueriesAsync(async () =>
            Assert.That((await Api.Projects(session).MembersAsync(project, Cancellation)).Count, Is.EqualTo(8), "members"));

        Assert.That(eight, Is.EqualTo(two), "queries with 8 people, as with 2");
    }

    private async Task AssertSameQueriesForEightProjectsAsForTwoAsync(Func<int, Task> read)
    {
        await GrantedProjectsAsync(2);
        var two = await QueriesAsync(() => read(2));

        await GrantedProjectsAsync(6);
        var eight = await QueriesAsync(() => read(8));

        Assert.That(eight, Is.EqualTo(two), "queries with 8 projects, as with 2");
    }

    /// <summary>The statements of one <paramref name="read"/>, after one that warmed the host.</summary>
    private async Task<int> QueriesAsync(Func<Task> read)
    {
        using var counter = new StatementCounter(Api.TraceId);
        await read();
        counter.Reset();
        await read();
        Assert.That(counter.Queries, Is.Not.Empty, "the counter saw the request");
        await TestContext.Out.WriteLineAsync($"queries: {counter.Queries.Count}");
        return counter.Queries.Count;
    }

    private async Task GrantedProjectsAsync(int more)
    {
        foreach (var _ in Enumerable.Range(0, more))
        {
            var project = await Seed.ProjectWithWorkAsync(company, $"P{++projects}", Cancellation);
            await Seed.ProjectGrantAsync(company, RoleIds.Manager, caller, project, Cancellation);
        }
    }

    private async Task MembersAsync(Guid project, int more)
    {
        foreach (var _ in Enumerable.Range(0, more))
        {
            var person = await Seed.ActiveMemberAsync(company, "colleague", "C. Olleague", Cancellation);
            await Seed.ProjectGrantAsync(company, RoleIds.Member, person, project, Cancellation);
        }
    }
}
