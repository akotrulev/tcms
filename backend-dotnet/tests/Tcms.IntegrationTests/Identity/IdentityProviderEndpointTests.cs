using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>/identity-providers</c> — the CRUD that is gated by <c>company:idp</c>, validated and audited, and the first surface
/// that takes a recoverable credential, which no read path may echo. Ported from
/// <c>backend/src/test/java/com/tcms/identity/IdentityProviderEndpointTest.java</c>; its nested groups (Gate,
/// Registration, Secret, Validation, Directories, Tenancy, EmailDomains) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own two companies: NORTH with a Company Admin and a plain member (the baseline only), SOUTH with
/// its own Company Admin. Sessions are signed as the target signs them (<see cref="BothBackendsTest.IssuedSessionAsync"/>),
/// as the Java issued them through <c>SessionTokens</c>. The secret assertions read the raw body, because the failure
/// they prevent is a field nobody expected.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class IdentityProviderEndpointTests : BothBackendsTest
{
    private const string RegisteredAction = "identity_provider.registered";

    private Guid north;
    private string admin = string.Empty;
    private string member = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        north = await Seed.CompanyAsync(Cancellation);
        var south = await Seed.CompanyAsync(Cancellation);
        var adminId = await Seed.AccountAsync(NewAddress("idp-admin"), "A. Admin", null, Cancellation);
        var memberId = await Seed.AccountAsync(NewAddress("idp-member"), "M. Member", null, Cancellation);
        var outsiderId = await Seed.AccountAsync(NewAddress("idp-outsider"), "O. Outsider", null, Cancellation);
        await Seed.MembershipAsync(north, adminId, "A. Admin", MembershipState.Active, Cancellation);
        await Seed.MembershipAsync(north, memberId, "M. Member", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.CompanyReadBaselineAsync(north, Cancellation);
        await Seed.MembershipAsync(south, outsiderId, "O. Outsider", MembershipState.Active, Cancellation);
        await Seed.CompanyGrantAsync(south, RoleIds.CompanyAdmin, outsiderId, Cancellation);
        await Seed.CompanyReadBaselineAsync(south, Cancellation);
        admin = await IssuedSessionAsync(adminId, north);
        member = await IssuedSessionAsync(memberId, north);
        outsider = await IssuedSessionAsync(outsiderId, south);
    }

    [Test]
    public async Task Should_AnswerUnauthorized_When_TheProvidersAreAskedAnonymously()
    {
        var list = await Api.IdentityProviders(string.Empty).ListRawAsync(Cancellation);
        var register = await Api.IdentityProviders(string.Empty).RegisterRawAsync(IdentityProviderBodies.Oidc, Cancellation);
        var domains = await Api.IdentityProviders(string.Empty).DomainsRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "GET /identity-providers");
            Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "POST /identity-providers");
            Assert.That(domains.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "GET /identity-providers/email-domains");
        });
    }

    [Test]
    public async Task Gate_Should_RefuseAPlainMemberOnAllFiveOperations_When_TheyLackCompanyIdp()
    {
        var registered = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var list = await Api.IdentityProviders(member).ListRawAsync(Cancellation);
        var register = await Api.IdentityProviders(member).RegisterRawAsync(IdentityProviderBodies.Oidc, Cancellation);
        var domains = await Api.IdentityProviders(member).DomainsRawAsync(Cancellation);
        var putDomains = await Api.IdentityProviders(member).PutDomainsRawAsync(new EmailDomains(["acme.test"]), Cancellation);
        var update = await Api.IdentityProviders(member).UpdateRawAsync(registered.Id, IdentityProviderBodies.Oidc, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "list");
            Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "register");
            Assert.That(domains.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "list domains");
            Assert.That(putDomains.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "replace domains");
            Assert.That(update.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "edit");
        });
    }

    [Test]
    public async Task Gate_Should_RefuseTheListRatherThanEmptyIt_When_ThePlainMemberAsks()
    {
        var refused = await Api.IdentityProviders(member).ListRawAsync(Cancellation);
        var allowed = await Api.IdentityProviders(admin).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
                "200 with [] would claim the company has no providers, a different sentence from 'you may not ask'");
            Assert.That(allowed.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the Company Admin");
        });
    }

    [Test]
    public async Task Gate_Should_RefuseBeforeJudgingThePayload_When_APlainMemberSendsAnInvalidBody()
    {
        var invalid = IdentityProviderBodies.Oidc with { Key = string.Empty, DisplayName = string.Empty, IssuerUri = "not-a-url", ClientSecret = string.Empty };

        var response = await Api.IdentityProviders(member).RegisterRawAsync(invalid, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden),
            "judging it first would tell a caller without the permission which keys are taken");
    }

    [Test]
    public async Task Registration_Should_ProduceADisabledProvider_When_TheBodyAsksForEnabled()
    {
        var created = await Api.IdentityProviders(admin).RegisterAsync(
            IdentityProviderBodies.Oidc with { Enabled = true }, HttpStatusCode.Created, Cancellation);

        Assert.That(created.Enabled, Is.False, "an issuer typed wrong would be a sign-in route that refuses everybody");
    }

    [Test]
    public async Task Registration_Should_ListTheDisabledProvider_When_OneIsRegistered()
    {
        await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var listed = await Api.IdentityProviders(admin).ListAsync(HttpStatusCode.OK, Cancellation);

        Assert.That(listed, Has.Count.EqualTo(1), "a list that hid it could not be used to enable it");
        Assert.That(listed[0].Enabled, Is.False);
    }

    [Test]
    public async Task Registration_Should_EnableTheProvider_When_AnEditAsksForIt()
    {
        var registered = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var edited = await Api.IdentityProviders(admin).UpdateAsync(
            registered.Id, IdentityProviderBodies.Oidc with { Enabled = true }, HttpStatusCode.OK, Cancellation);

        Assert.That(edited.Enabled, Is.True, "enabling is a second, deliberate act");
    }

    [Test]
    public async Task Secret_Should_AppearOnNoReadPath_When_TheProviderIsRegisteredListedAndEdited()
    {
        var created = await Api.IdentityProviders(admin).RegisterRawAsync(IdentityProviderBodies.Oidc, Cancellation);
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), created.Content);
        var id = ApiClient.Deserialize<IdentityProvider>(created).Id;
        var listed = await Api.IdentityProviders(admin).ListRawAsync(Cancellation);
        var edited = await Api.IdentityProviders(admin).UpdateRawAsync(id, IdentityProviderBodies.Oidc, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.OK), "list");
            Assert.That(edited.StatusCode, Is.EqualTo(HttpStatusCode.OK), "edit");
            Assert.That(created.Content, Does.Not.Contain(IdentityProviderBodies.ClientSecret), "registration");
            Assert.That(listed.Content, Does.Not.Contain(IdentityProviderBodies.ClientSecret), "list");
            Assert.That(edited.Content, Does.Not.Contain(IdentityProviderBodies.ClientSecret), "edit");
            Assert.That(created.Content, Does.Not.Contain("\"clientSecret\""), "no such field on the registration answer");
            Assert.That(listed.Content, Does.Not.Contain("\"clientSecret\""), "no such field on the list");
            Assert.That(edited.Content, Does.Not.Contain("\"clientSecret\""), "no such field on the edit answer");
        });
    }

    [Test]
    public async Task Secret_Should_SayOnlyThatOneIsSet_When_TheProviderHasASecret()
    {
        var created = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        Assert.That(created.ClientSecretSet, Is.True);
    }

    [Test]
    public async Task Secret_Should_StayOutOfTheAuditRow_When_TheProviderIsRegistered()
    {
        await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var changes = await Federation.AuditChangesAsync(north, RegisteredAction, Cancellation);

        Assert.That(changes, Is.Not.Null, $"no {RegisteredAction} audit row was written");
        Assert.Multiple(() =>
        {
            Assert.That(changes, Does.Not.Contain(IdentityProviderBodies.ClientSecret), "the client's own admins read this table");
            Assert.That(changes, Does.Not.Contain("clientSecret"));
        });
    }

    [Test]
    public async Task Secret_Should_KeepTheStoredSecret_When_AnEditOmitsIt()
    {
        var registered = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var edited = await Api.IdentityProviders(admin).UpdateAsync(
            registered.Id, IdentityProviderBodies.Oidc with { DisplayName = "Renamed", ClientSecret = null }, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(edited.DisplayName, Is.EqualTo("Renamed"));
            Assert.That(edited.ClientSecretSet, Is.True, "no read path echoes it, so an edit form has nothing to resend: omission keeps");
        });
    }

    [Test]
    public async Task Validation_Should_RefuseOnIssuerUri_When_TheIssuerIsPlainHttp()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(
            IdentityProviderBodies.Oidc with { DisplayName = "Keycloak", Key = "keycloak", IssuerUri = "http://keycloak.localtest.me:8081" },
            Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"the jwks_uri is read from this URL, so plain HTTP lets anyone on the path choose the keys: {response.Content}");
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors, Does.ContainKey("issuerUri"));
    }

    [Test]
    public async Task Validation_Should_KeepTheKey_When_AnEditOmitsKeyAndKind()
    {
        var registered = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var edited = await Api.IdentityProviders(admin).UpdateAsync(
            registered.Id,
            new IdentityProviderBodyDto { DisplayName = "Renamed", IssuerUri = IdentityProviderBodies.Issuer, ClientId = "tcms" },
            HttpStatusCode.OK,
            Cancellation);

        Assert.That(edited.Key, Is.EqualTo("acme-sso"), "set once at registration; an edit's key is never read");
    }

    [Test]
    public async Task Validation_Should_RefuseOnKey_When_TheKeyIsNotAKey()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(
            IdentityProviderBodies.Oidc with { DisplayName = "Acme", Key = "Not A Key" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors, Does.ContainKey("key"));
    }

    [Test]
    public async Task Directories_Should_RefuseOnIssuerUri_When_TheUrlIsPlainLdapWithoutStartTls()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(
            IdentityProviderBodies.Directory with { IssuerUri = "ldap://dc.acme.test:389", StartTls = false }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest),
            $"a plain bind sends the person's own directory password in the clear: {response.Content}");
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors, Does.ContainKey("issuerUri"));
    }

    [Test]
    public async Task Directories_Should_Register_When_PlainLdapUsesStartTls()
    {
        var created = await Api.IdentityProviders(admin).RegisterAsync(
            IdentityProviderBodies.Directory with { IssuerUri = "ldap://dc.acme.test:389", StartTls = true }, HttpStatusCode.Created, Cancellation);

        Assert.That(created.StartTls, Is.True);
    }

    [Test]
    public async Task Directories_Should_RefuseOnUserSearchFilter_When_TheFilterLacksThePlaceholder()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(
            IdentityProviderBodies.Directory with { UserSearchFilter = "(mail=*)" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors, Does.ContainKey("userSearchFilter"));
    }

    [Test]
    public async Task Directories_Should_RefuseOnBothFields_When_TheSearchBaseAndIdAttributeAreBlank()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(
            IdentityProviderBodies.Directory with { UserSearchBase = string.Empty, UserIdAttribute = string.Empty }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var errors = ApiClient.Deserialize<Problem>(response).Errors;
        Assert.Multiple(() =>
        {
            Assert.That(errors, Does.ContainKey("userSearchBase"));
            Assert.That(errors, Does.ContainKey("userIdAttribute"));
        });
    }

    [Test]
    public async Task Directories_Should_SayOnlyThatABindPasswordIsSet_When_ADirectoryIsRegistered()
    {
        var response = await Api.IdentityProviders(admin).RegisterRawAsync(IdentityProviderBodies.Directory, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<IdentityProvider>(response).BindPasswordSet, Is.True);
            Assert.That(response.Content, Does.Not.Contain(IdentityProviderBodies.BindPassword), "the value is in no response");
        });
    }

    [Test]
    public async Task Directories_Should_StoreNoClientIdAndAuditNoPassword_When_ADirectoryIsRegistered()
    {
        var created = await Api.IdentityProviders(admin).RegisterAsync(IdentityProviderBodies.Directory, HttpStatusCode.Created, Cancellation);
        var audit = await Federation.AuditChangesAsync(north, RegisteredAction, Cancellation);

        Assert.That(audit, Is.Not.Null, $"no {RegisteredAction} audit row was written");
        Assert.Multiple(() =>
        {
            Assert.That(created.ClientId, Is.Null, "ck_identity_provider_shape requires it null on an LDAP row");
            Assert.That(audit, Does.Not.Contain(IdentityProviderBodies.BindPassword), "the client's own admins read this table");
            Assert.That(audit, Does.Contain("userSearchBase"));
        });
    }

    [Test]
    public async Task CrossCompany_Should_HideAndRefuseWithNotFound_When_TheProviderIsAnotherCompanys()
    {
        var theirs = await Api.IdentityProviders(outsider).RegisterAsync(IdentityProviderBodies.Oidc, HttpStatusCode.Created, Cancellation);

        var ours = await Api.IdentityProviders(admin).ListAsync(HttpStatusCode.OK, Cancellation);
        var edit = await Api.IdentityProviders(admin).UpdateRawAsync(theirs.Id, IdentityProviderBodies.Oidc, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ours, Is.Empty, "absent from the list");
            Assert.That(edit.StatusCode, Is.EqualTo(HttpStatusCode.NotFound),
                "under RLS the row is not there to be refused; a 403 would make the id an oracle");
        });
    }

    [Test]
    public async Task EmailDomains_Should_LowerCaseAndReplaceTheWholeSet_When_DomainsAreClaimed()
    {
        var first = await Api.IdentityProviders(admin).PutDomainsAsync(new EmailDomains(["ACME.test", "b.test"]), HttpStatusCode.OK, Cancellation);
        var second = await Api.IdentityProviders(admin).PutDomainsAsync(new EmailDomains(["b.test"]), HttpStatusCode.OK, Cancellation);
        var read = await Api.IdentityProviders(admin).DomainsAsync(HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(first.Domains, Is.EqualTo(new[] { "acme.test", "b.test" }), "lower-cased");
            Assert.That(second.Domains, Is.EqualTo(new[] { "b.test" }), "a replace, not a merge");
            Assert.That(read.Domains, Is.EqualTo(new[] { "b.test" }), "read back");
        });
    }

    [Test]
    public async Task EmailDomains_Should_RefuseOnDomains_When_AnAddressIsGivenForADomain()
    {
        var response = await Api.IdentityProviders(admin).PutDomainsRawAsync(new EmailDomains(["kim@acme.test"]), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Errors, Does.ContainKey("domains"));
    }

    [Test]
    public async Task EmailDomains_Should_LetAnotherCompanyClaimIt_When_TheDomainIsAlreadyClaimed()
    {
        var ours = await Api.IdentityProviders(admin).PutDomainsRawAsync(new EmailDomains(["shared.test"]), Cancellation);
        var theirs = await Api.IdentityProviders(outsider).PutDomainsRawAsync(new EmailDomains(["shared.test"]), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ours.StatusCode, Is.EqualTo(HttpStatusCode.OK), "NORTH");
            Assert.That(theirs.StatusCode, Is.EqualTo(HttpStatusCode.OK),
                "a claim is not ownership: refusing would tell SOUTH somebody else claimed it (§6r)");
        });
    }
}
