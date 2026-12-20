using System.Net;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>GET /permissions/{permission}/grantees</c> — the endpoint a refusal reads: a person in this company who holds the
/// permission, by display name and nothing else, to a caller who holds nothing. Ported from
/// <c>backend/src/test/java/com/tcms/identity/GranteeEndpointTest.java</c>.
/// </summary>
/// <remarks>
/// Each test has its own two companies: NORTH with a Company Admin (who holds <c>token:issue</c>) and a Member on one
/// project, SOUTH with its own Company Admin, who holds the same key and must never be named. As in the Java fixture,
/// nobody holds the membership baseline. The isolation and shape assertions read the raw body, because a field the
/// server sends and a client declines to render is invisible to an assertion that reads by name. One case is added:
/// the anonymous <c>401</c>.
/// </remarks>
[TestFixture]
public sealed class GranteeEndpointTests : ApiTest
{
    private const string AdminName = "Dana Whitfield";
    private const string OutsiderName = "Someone Else";
    private const string TokenIssue = "token:issue";

    private Guid adminId;
    private string adminEmail = string.Empty;
    private string viewer = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        var north = await Seed.CompanyAsync(Cancellation);
        var south = await Seed.CompanyAsync(Cancellation);
        var atlas = await Seed.ProjectAsync(north, "ATL", Cancellation);
        adminEmail = NewAddress("grantee-admin");
        adminId = await Seed.AccountAsync(adminEmail, adminEmail, null, Cancellation);
        var viewerId = await Seed.AccountAsync(NewAddress("grantee-viewer"), "viewer", null, Cancellation);
        var outsiderId = await Seed.AccountAsync(NewAddress("grantee-outsider"), "outsider", null, Cancellation);
        await Seed.MembershipAsync(north, adminId, AdminName, MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(north, viewerId, "V. Viewer", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.Member, viewerId, atlas, Cancellation); // 034: was Viewer. A Member: refused the company-scope read all the same, holding no token:issue.
        await Seed.MembershipAsync(south, outsiderId, OutsiderName, MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(south, RoleIds.CompanyAdmin, outsiderId, Cancellation);
        viewer = await IssuedSessionAsync(viewerId, north);
    }

    [Test]
    public async Task Should_NameAHolder_When_ACallerWhoHoldsNothingAsks()
    {
        var grantees = await Api.Grantees(viewer).ListAsync(TokenIssue, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(grantees.Permission, Is.EqualTo(TokenIssue));
            Assert.That(grantees.Grantees.Select(grantee => grantee.DisplayName), Is.EqualTo(new[] { AdminName }));
        });
    }

    [Test]
    public async Task Should_NeverNameSomebodyFromAnotherCompany_When_TheyHoldTheSameKey()
    {
        var raw = await Api.Grantees(viewer).ListRawAsync(TokenIssue, Cancellation);

        Assert.That(raw.StatusCode, Is.EqualTo(HttpStatusCode.OK), raw.Content);
        Assert.Multiple(() =>
        {
            Assert.That(raw.Content, Does.Not.Contain(OutsiderName), "a name across the tenancy boundary");
            Assert.That(raw.Content, Does.Contain(AdminName));
        });
    }

    [Test]
    public async Task Should_ReturnANameAndNothingElse_When_AHolderIsNamed()
    {
        var raw = await Api.Grantees(viewer).ListRawAsync(TokenIssue, Cancellation);

        Assert.That(raw.StatusCode, Is.EqualTo(HttpStatusCode.OK), raw.Content);
        var grantees = ApiClient.Deserialize<Tcms.Http.Contract.GranteeList>(raw);
        Assert.Multiple(() =>
        {
            Assert.That(grantees.Grantees, Has.Count.EqualTo(1), "the body read strictly: displayName is its one field");
            Assert.That(raw.Content, Does.Not.Contain(adminEmail), "no email");
            Assert.That(raw.Content, Does.Not.Contain(adminId.ToString()), "no id");
            Assert.That(raw.Content, Does.Not.Contain("Company Admin"), "no role");
        });
    }

    [Test]
    public async Task Should_AnswerEmpty_When_NobodyHereHoldsTheKey()
    {
        var grantees = await Api.Grantees(viewer).ListAsync("permission:that:nobody:holds", Cancellation);

        Assert.That(grantees.Grantees, Is.Empty, "an unknown key and an unheld one are the same answer: nobody here");
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_AskedAnonymously()
    {
        var response = await Api.Grantees(string.Empty).ListRawAsync(TokenIssue, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
