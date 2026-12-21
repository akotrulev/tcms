using Microsoft.AspNetCore.Http;
using Tcms.Http.Contract;
using IdentityQualifier = Tcms.Identity.PermissionQualifier;

namespace Tcms.Auth.UnitTests;

/// <summary>The small pure pieces of the auth surface: what is public, what a log line may carry, a permission on the wire.</summary>
[TestFixture]
public sealed class AuthSurfaceTests
{
    [TestCase("/api/v1/auth/login", true)]
    [TestCase("/api/v1/auth/invitations/x", true)]
    [TestCase("/actuator/health", true)]
    [TestCase("/actuator/health/ready", true)]
    [TestCase("/actuator/env", false)]
    [TestCase("/api/v1/hooks/github/3f2c", true)]
    [TestCase("/api/v1/hooks/githubx", false)]
    [TestCase("/api/v1/hooks", false)]
    [TestCase("/api/v1/authority", false)]
    [TestCase("/api/v1/me", false)]
    public void Should_OpenOnlyTheAuthRoutesAndHealth_When_ARequestIsAnonymous(string path, bool open)
    {
        Assert.That(PublicRoutes.IsPublic(new PathString(path)), Is.EqualTo(open));
    }

    [TestCase("/api/v1/hooks/github/3f2c", true)]
    [TestCase("/api/v1/hooks/githubx", false)]
    [TestCase("/api/v1/hooks", false)]
    [TestCase("/API/v1/hooks/github/3f2c", false)]
    [TestCase("/api/v1/auth/login", false)]
    public void Should_SkipAuthenticationOnlyForAGithubDelivery(string path, bool skipped)
    {
        Assert.That(PublicRoutes.IsGithubHook(new PathString(path)), Is.EqualTo(skipped));
    }

    [TestCase("/api/v1/assist/gateway/models", true)]
    [TestCase("/api/v1/assist/gateway/leases/x/result", true)]
    [TestCase("/api/v1/assist/gatewayx", false)]
    [TestCase("/api/v1/assist/sessions", false)]
    [TestCase("/api/v1/assist", false)]
    public void Should_LeaveTheGatewaysRoutesToItsSecret(string path, bool own)
    {
        Assert.Multiple(() =>
        {
            Assert.That(PublicRoutes.IsPublic(new PathString(path)), Is.EqualTo(own));
            Assert.That(PublicRoutes.CarriesItsOwnCredential(new PathString(path)), Is.EqualTo(own));
        });
    }

    [TestCase("PUT", "/api/v1/upload-links/secret", true)]
    [TestCase("PUT", "/api/v1/upload-links/secret/", true)]
    [TestCase("PUT", "/api/v1/upload-links", false)]
    [TestCase("PUT", "/api/v1/upload-links/", false)]
    [TestCase("PUT", "/api/v1/upload-links/secret/more", false)]
    [TestCase("GET", "/api/v1/upload-links/secret", false)]
    [TestCase("POST", "/api/v1/upload-links/secret", false)]
    [TestCase("PUT", "/api/v1/issues/TC-1", false)]
    [TestCase("GET", "/api/v1/auth/providers", true)]
    public void Should_OpenOnlyThePutOfOneUploadLink_When_ARequestIsAnonymous(string method, string path, bool open)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method;
        request.Path = path;

        Assert.That(PublicRoutes.IsPublic(request), Is.EqualTo(open));
    }

    [TestCase(null, "-")]
    [TestCase("", "-")]
    [TestCase("/a b\"c\nd", "/a_b_c_d")]
    public void Should_FlattenAStrangersInput_When_ItIsLogged(string? value, string expected)
    {
        Assert.That(AbuseLog.Clean(value), Is.EqualTo(expected));
    }

    [Test]
    public void Should_BoundALoggedValue_When_ItIsLong()
    {
        Assert.That(AbuseLog.Clean(new string('x', 1000)), Has.Length.EqualTo(254));
    }

    [TestCase(IdentityQualifier.All, PermissionQualifier.ALL)]
    [TestCase(IdentityQualifier.Own, PermissionQualifier.OWN)]
    [TestCase(IdentityQualifier.PlanScope, PermissionQualifier.PLAN_SCOPE)]
    public void Should_NameTheQualifierAsTheContractDoes_When_APermissionIsAnswered(IdentityQualifier held, PermissionQualifier wire)
    {
        Assert.That(ContractPermissions.Of("project:contribute", held), Is.EqualTo(new HeldPermission(PermissionKey.ProjectContribute, wire)));
    }

    [Test]
    public void Should_FailLoudly_When_TheCatalogueNamesAKeyTheContractDoesNot()
    {
        Assert.That(() => ContractPermissions.Of("made:up", IdentityQualifier.All), Throws.InvalidOperationException);
    }

    [Test]
    public void Should_FailLoudly_When_APermissionIsHeldAtNone()
    {
        Assert.That(() => ContractPermissions.Of("suite:manage", IdentityQualifier.None), Throws.InvalidOperationException);
    }

    [TestCase("Bearer abc", "abc")]
    [TestCase("bearer abc", "abc")]
    [TestCase("Basic abc", null)]
    [TestCase("", null)]
    public void Should_ReadOnlyABearerCredential_When_TheHeaderIsPresent(string header, string? expected)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = header;

        Assert.That(BearerCredential.Of(context.Request), Is.EqualTo(expected));
    }
}
