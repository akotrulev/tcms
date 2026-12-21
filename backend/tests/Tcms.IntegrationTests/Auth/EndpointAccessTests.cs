using System.Net;
using RestSharp;
using Tcms.IntegrationTests.Harness;
using Tcms.Server;

namespace Tcms.IntegrationTests.Auth;

/// <summary>
/// "Deny by default", walked rather than claimed: every operation outside the deliberately public set refuses an
/// anonymous caller with a bodiless <c>401</c>, and only the health probe is open on the actuator. Ported from
/// <c>backend/src/test/java/com/tcms/auth/EndpointAccessTest.java</c>.
/// </summary>
/// <remarks>
/// The Java walked the live handler mapping; this walks the contract's operations, which both backends serve (plan
/// 025 D9: the .NET answers every operation it has not ported with the 501 stub). Either way the list is derived,
/// never remembered — a new operation is covered without an edit here.
/// </remarks>
[TestFixture]
public sealed class EndpointAccessTests : ApiTest
{
    /// <summary>
    /// The open operations, each for the Java's reason: you cannot present a session to obtain one (login, the SSO,
    /// LDAP and social legs); discarding a token proves nothing (logout); an invitee has no account yet
    /// (invitations); the sign-in form asks before anybody holds anything (providers); a hosted assistant sends its
    /// one file with no session, the link being the credential (upload links, plan 035); GitHub signs each delivery with the
    /// repository's secret and sends nothing else (the webhook, plan 038); the AI gateway sends its own secret, which each endpoint checks,
    /// and with AI off they are not there at all (plan 039). Adding one is a decision
    /// about the attack surface.
    /// </summary>
    private static readonly HashSet<string> DeliberatelyPublic = new(StringComparer.Ordinal)
    {
        "/auth/login",
        "/auth/logout",
        "/auth/invitations/{}",
        "/auth/invitations/{}/accept",
        "/auth/providers",
        "/auth/sso/{}/authorize",
        "/auth/sso/callback",
        "/auth/ldap/{}/login",
        "/auth/social/providers",
        "/auth/social/{}/authorize",
        "/auth/social/callback",
        "/upload-links/{}",
        "/hooks/github/{}",
        "/assist/gateway/models",
        "/assist/gateway/jobs/claim",
        "/assist/gateway/leases/{}/result",
    };

    private IReadOnlyList<ContractOperation> guarded = [];

    [OneTimeSetUp]
    public async Task ReadTheContractsGuardedOperations()
    {
        var contract = await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, Cancellation);
        guarded = ContractDocument.ReadOperations(contract)
            .Where(operation => !DeliberatelyPublic.Contains(System.Text.RegularExpressions.Regex.Replace(operation.Path, "\\{[^}]+}", "{}")))
            .ToList();
    }

    [Test]
    public async Task Should_RefuseAnAnonymousCallerWithABodiless401_When_TheOperationIsNotPublic()
    {
        var answers = await Api.Operations(string.Empty).SweepAsync(guarded, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(guarded, Is.Not.Empty, "the contract read as no operations at all");
            Assert.That(
                answers.Where(answer => answer.Status != HttpStatusCode.Unauthorized).Select(answer => answer.ToString()),
                Is.Empty,
                "answered an anonymous caller with something other than 401: either it belongs behind the session, or "
                + "it is public and joins DeliberatelyPublic with its reason. Do not widen a matcher to pass.");
            Assert.That(
                answers.Where(answer => answer.Status == HttpStatusCode.Unauthorized && answer.Body.Length > 0)
                    .Select(answer => answer.ToString()),
                Is.Empty,
                "a 401 with a body: the contract's Unauthorized declares no content, and a body tells the four causes apart");
        });
    }

    [Test]
    public async Task Should_OpenOnlyTheHealthProbe_When_TheActuatorIsAskedAnonymously()
    {
        var health = await Api.Health.GetRawAsync(Cancellation);
        var environment = await Api.Operations(string.Empty).SendRawAsync(Method.Get, "/actuator/env", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the container's probe runs before anything holds a credential");
            Assert.That(environment.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized),
                "/actuator/env would publish the database password and the signing key");
        });
    }
}
