using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>The harness's own check: a budget test is worth nothing if the counter sees no statement, or another client's.</summary>
[TestFixture]
public sealed class StatementCounterTests : ApiTest
{
    private string member = string.Empty;

    [SetUp]
    public async Task SeedAMember()
    {
        var company = await Seed.NamedCompanyAsync("Counted", Cancellation);
        member = await IssuedSessionAsync(await Seed.ActiveMemberAsync(company, "counted", "C. Ounted", Cancellation), company);
    }

    [Test]
    public async Task Should_CountTheStatements_When_TheClientSendsARequest()
    {
        using var counter = new StatementCounter(Api.TraceId);

        await Api.Me(member).GetAsync(HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(counter.Queries, Is.Not.Empty, "queries");
            Assert.That(counter.ConnectionsOpened, Is.Positive, "connections opened");
        });
    }

    [Test]
    public async Task Should_CountNothing_When_AnotherClientSendsTheRequest()
    {
        using var counter = new StatementCounter(Api.TraceId);
        using var other = NewClient();

        await other.Me(member).GetAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(counter.Queries, Is.Empty);
    }
}
