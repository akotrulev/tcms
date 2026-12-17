using Tcms.Http.Contract;

namespace Tcms.Identity.UnitTests.Federation;

/// <summary>
/// The Java <c>IdentityProviderService.validate</c> rules, which need no database (Q2's <c>IdentityProviderEndpointTests</c>
/// prove them over HTTP): what a registration or edit is refused for, keyed by the field the form shows it on.
/// </summary>
[TestFixture]
public sealed class IdentityProviderValidationTests
{
    private static IdentityProviderBody Issuer(string? key = "acme-sso", string? issuer = "https://idp.acme.test", string? clientId = "tcms", string? name = "Acme SSO") =>
        new(key, IdentityProviderKind.OIDC, name, issuer, clientId, null, null, null, null, null, null, null, null, null, null, null, null, null);

    private static IdentityProviderBody Directory(string? url = "ldaps://dc.acme.test", bool? startTls = null, string? filter = "(mail={0})", string? searchBase = "ou=people,dc=acme,dc=test", string? idAttribute = "entryUUID") =>
        new("acme-ad", IdentityProviderKind.LDAP, "Acme AD", url, null, null, "cn=svc", "pw", startTls, searchBase, filter, idAttribute, "mail", "cn", null, null, null, null);

    private static IReadOnlyCollection<string> FieldsRefused(IdentityProviderBody body, bool registering = true) =>
        [.. IdentityProviderValidation.Of(body, registering).Keys];

    [Test]
    public void Should_AcceptAnIssuer_When_EveryFieldIsValid() => Assert.That(FieldsRefused(Issuer()), Is.Empty);

    [Test]
    public void Should_AcceptADirectory_When_EveryFieldIsValid() => Assert.That(FieldsRefused(Directory()), Is.Empty);

    [TestCase("Acme")]
    [TestCase("-acme")]
    [TestCase("acme-")]
    [TestCase("a")]
    [TestCase(null)]
    public void Should_RefuseTheKey_When_ItIsNotLowercaseHyphenated(string? key) => Assert.That(FieldsRefused(Issuer(key: key)), Is.EqualTo(new[] { "key" }));

    [Test]
    public void Should_RefuseTheKey_When_ItIsLongerThanSixty() =>
        Assert.That(FieldsRefused(Issuer(key: new string('a', 61))), Is.EqualTo(new[] { "key" }));

    [Test]
    public void Should_IgnoreKeyAndKind_When_Editing() =>
        Assert.That(FieldsRefused(Issuer(key: "NOT A KEY") with { Kind = null }, registering: false), Is.Empty);

    [Test]
    public void Should_RefuseTheKind_When_RegisteringWithoutOne() =>
        Assert.That(FieldsRefused(Issuer() with { Kind = null }), Is.EqualTo(new[] { "kind" }));

    [TestCase(null)]
    [TestCase("  ")]
    public void Should_RefuseTheDisplayName_When_ItIsBlank(string? name) => Assert.That(FieldsRefused(Issuer(name: name)), Is.EqualTo(new[] { "displayName" }));

    [Test]
    public void Should_RefuseTheDisplayName_When_ItIsLongerThan120() =>
        Assert.That(FieldsRefused(Issuer(name: new string('n', 121))), Is.EqualTo(new[] { "displayName" }));

    [TestCase("http://idp.acme.test")]
    [TestCase(null)]
    public void Should_RefuseTheIssuer_When_ItIsNotHttps(string? issuer) => Assert.That(FieldsRefused(Issuer(issuer: issuer)), Is.EqualTo(new[] { "issuerUri" }));

    [Test]
    public void Should_RefuseTheClientId_When_ItIsBlank() => Assert.That(FieldsRefused(Issuer(clientId: " ")), Is.EqualTo(new[] { "clientId" }));

    [Test]
    public void Should_RefuseThePlainUrl_When_StartTlsIsOff() =>
        Assert.That(FieldsRefused(Directory(url: "ldap://dc.acme.test", startTls: false)), Is.EqualTo(new[] { "issuerUri" }));

    [Test]
    public void Should_AcceptThePlainUrl_When_StartTlsIsOn() =>
        Assert.That(FieldsRefused(Directory(url: "ldap://dc.acme.test", startTls: true)), Is.Empty);

    [Test]
    public void Should_RefuseTheUrl_When_ItIsNotLdap() =>
        Assert.That(FieldsRefused(Directory(url: "https://dc.acme.test")), Is.EqualTo(new[] { "issuerUri" }));

    [TestCase("(mail=kim)")]
    [TestCase(null)]
    public void Should_RefuseTheFilter_When_ItHasNoPlaceholder(string? filter) =>
        Assert.That(FieldsRefused(Directory(filter: filter)), Is.EqualTo(new[] { "userSearchFilter" }));

    [Test]
    public void Should_RefuseEveryMissingDirectoryField_When_SeveralAreBlank() =>
        Assert.That(FieldsRefused(Directory(searchBase: null, idAttribute: " ")), Is.EquivalentTo(new[] { "userSearchBase", "userIdAttribute" }));
}
