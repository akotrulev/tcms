using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Identity;

/// <summary>
/// <c>/api-tokens</c>: <c>token:issue</c> decides (administering a project is not it), the secret exists exactly once —
/// in the creation answer, never in the list or the audit row — its digest lands in <c>api_token_lookup</c>, and a
/// revoked token's name is free again. Ported from <c>backend/src/test/java/com/tcms/identity/ApiTokenEndpointTest.java</c>;
/// its nested groups (Gate, Secret, Validation, Revoking, Isolation) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own Northwind (a Company Admin, a Test Lead on Atlas, an ACTIVE member holding nothing) and
/// Southwind (its own Company Admin), both with the membership baseline, as the Java seeded them. The secret's shape
/// (the <c>tcms_</c> marker, 43 base64url characters, a 12-character prefix) is the Java's
/// <c>ApiTokenSecrets.PREFIX</c> and <c>ApiToken.PREFIX_LENGTH</c>. Two anonymous-<c>401</c> cases are added.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ApiTokenEndpointTests : BothBackendsTest
{
    private const string IssuedAction = "api_token.issued";
    private const int PrefixLength = 12;
    private const int SecretLength = 5 + 43;

    private Guid north;
    private Guid atlas;
    private Guid southProject;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string member = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTwoCompanies()
    {
        north = await Seed.NamedCompanyAsync("Northwind", Cancellation);
        var south = await Seed.NamedCompanyAsync("Southwind", Cancellation);
        atlas = await Seed.NamedProjectAsync(north, "ATK", "Atlas", Cancellation);
        southProject = await Seed.NamedProjectAsync(south, "STK", "Southwind Portal", Cancellation);

        var adminId = await Seed.ActiveMemberAsync(north, "token-admin", "A. Admin", Cancellation);
        var leadId = await Seed.ActiveMemberAsync(north, "token-lead", "L. Lead", Cancellation);
        var memberId = await Seed.ActiveMemberAsync(north, "token-member", "M. Member", Cancellation);
        var outsiderId = await Seed.ActiveMemberAsync(south, "token-outsider", "O. Outsider", Cancellation);

        await Seed.CompanyGrantAsync(north, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(north, RoleIds.TestLead, leadId, atlas, Cancellation);
        await Seed.CompanyGrantAsync(south, RoleIds.CompanyAdmin, outsiderId, Cancellation);
        await Seed.CompanyReadBaselineAsync(north, Cancellation);
        await Seed.CompanyReadBaselineAsync(south, Cancellation);

        admin = await IssuedSessionAsync(adminId, north);
        lead = await IssuedSessionAsync(leadId, north);
        member = await IssuedSessionAsync(memberId, north);
        outsider = await IssuedSessionAsync(outsiderId, south);
    }

    [Test]
    public async Task Gate_Should_IssueWithALocation_When_ACompanyAdminAsks()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var issued = ApiClient.Deserialize<IssuedApiToken>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.Headers?.FirstOrDefault(header => header.Name == "Location")?.Value, Is.EqualTo($"/api/v1/api-tokens/{issued.Token.Id:D}"));
            Assert.That(issued.Token.Name, Is.EqualTo("CI"));
            Assert.That(issued.Token.RoleName, Is.EqualTo("Automation Service"));
        });
    }

    [Test]
    public async Task Gate_Should_Refuse_When_ATestLeadIssues()
    {
        var response = await Api.ApiTokens(lead).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "leading a project is not issuing credentials");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_APlainMemberIssues()
    {
        var response = await Api.ApiTokens(member).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Gate_Should_RefuseBeforeJudgingThePayload_When_TheBodyIsInvalid()
    {
        var response = await Api.ApiTokens(member).IssueRawAsync(new ApiTokenInput(null, string.Empty, null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "a name probe for a caller who may not use one");
    }

    [Test]
    public async Task Gate_Should_RefuseTheListRatherThanEmptyIt_When_TheCallerHoldsNoTokenIssue()
    {
        var asLead = await Api.ApiTokens(lead).ListRawAsync(Cancellation);
        var asMember = await Api.ApiTokens(member).ListRawAsync(Cancellation);
        var asAdmin = await Api.ApiTokens(admin).ListRawAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(asLead.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "an empty array would claim the company has no tokens");
            Assert.That(asMember.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(asAdmin.StatusCode, Is.EqualTo(HttpStatusCode.OK), asAdmin.Content);
        });
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheIssueIsAnonymous()
    {
        var response = await Api.ApiTokens(string.Empty).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheRevokeIsAnonymous()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(string.Empty).RevokeRawAsync(issued.Token.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Secret_Should_BeReturnedOncePrefixedAndFullLength_When_ATokenIsIssued()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(issued.Secret, Does.StartWith(SecretMint.ApiTokenPrefix));
            Assert.That(issued.Secret, Has.Length.EqualTo(SecretLength), "32 bytes of entropy, base64url, plus the marker");
            Assert.That(issued.Token.TokenPrefix, Is.EqualTo(issued.Secret[..PrefixLength]));
        });
    }

    [Test]
    public async Task Secret_Should_BeAbsentFromTheList_When_TheTokensAreListed()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(admin).ListRawAsync(Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var listed = ApiClient.Deserialize<List<ApiToken>>(response);
        Assert.Multiple(() =>
        {
            Assert.That(response.Content, Does.Not.Contain(issued.Secret));
            Assert.That(response.Content, Does.Not.Contain("\"secret\""), "a nullable secret on the read type that one path fills");
            Assert.That(listed.Single().TokenPrefix, Is.EqualTo(issued.Secret[..PrefixLength]));
        });
    }

    [Test]
    public async Task Secret_Should_BeAbsentFromTheAuditRowAndItsPrefixPresent_When_ATokenIsIssued()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var rows = await Access.AuditRowsAsync(north, IssuedAction, Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1), $"no {IssuedAction} audit row was written");
        var changes = string.Join(" ", rows.Single().Changes.Values);
        Assert.Multiple(() =>
        {
            Assert.That(changes, Does.Not.Contain(issued.Secret), "the client's own admins read this trail");
            Assert.That(changes, Does.Contain(issued.Secret[..PrefixLength]), "the prefix matches the event to the row");
        });
    }

    [Test]
    public async Task Secret_Should_LandItsDigestInTheUnpolicedLookup_When_ATokenIsIssued()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var lookup = await Identity.LookupAsync(issued.Secret, Cancellation);

        Assert.That(lookup, Is.EqualTo(new ApiTokenLookupRow(issued.Token.Id, north)), "read with no company set, as the pre-authentication lookup reads it");
    }

    [Test]
    public async Task Secret_Should_Differ_When_TwoTokensAreIssued()
    {
        var first = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);
        var second = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "Nightly", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        Assert.That(second.Secret, Is.Not.EqualTo(first.Secret));
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnName_When_TheNameIsBlank()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "   ", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnName_When_ALiveTokenHasTheName()
    {
        await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_IssueAgain_When_TheNameBelongsToARevokedToken()
    {
        var first = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);
        var revoke = await Api.ApiTokens(admin).RevokeRawAsync(first.Token.Id, Cancellation);

        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(revoke.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), revoke.Content);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "the uniqueness is partial, for rotation");
        });
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnRole_When_TheRoleIsSystemScope()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.InstanceAdmin), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnRole_When_TheRoleIsTheMembershipBaseline()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, RoleIds.CompanyMember), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_IssueAnAgentToken_When_ItCarriesAnExpiry()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(TargetNow.AddDays(30), "Agent", null, RoleIds.Agent), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "non-assignable and issuable are different questions");
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnExpiry_When_AnAgentTokenHasNone()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "Agent", null, RoleIds.Agent), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "expiresAt"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnRole_When_TheRoleIsUnknown()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", null, Ids.NewId()), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a field error, not a 500");
        Assert.That(ApiClient.FieldErrors(response, "roleId"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnExpiry_When_TheExpiryHasPassed()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(
            new ApiTokenInput(TargetNow.AddDays(-1), "CI", null, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "expiresAt"), Is.Not.Empty, response.Content);
    }

    [Test]
    public async Task Validation_Should_IssueWithNoExpiry_When_NoneIsAsked()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        Assert.That(issued.Token.ExpiresAt, Is.Null, "an outage is worse than a live credential");
    }

    [Test]
    public async Task Validation_Should_AnswerNotFound_When_TheProjectIsASiblingCompanys()
    {
        var response = await Api.ApiTokens(admin).IssueRawAsync(new ApiTokenInput(null, "CI", southProject, RoleIds.AutomationService), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the status is not an oracle");
    }

    [Test]
    public async Task Validation_Should_CarryTheProject_When_ItIsThisCompanys()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", atlas, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        Assert.That(issued.Token.ProjectId, Is.EqualTo(atlas));
    }

    [Test]
    public async Task Revoking_Should_KeepTheTokenListedWithItsRevocation_When_ItIsRevoked()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(admin).RevokeRawAsync(issued.Token.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var listed = await Api.ApiTokens(admin).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(listed, Has.Count.EqualTo(1));
            Assert.That(listed.Single().RevokedAt, Is.Not.Null, "a revoked token is evidence");
        });
    }

    [Test]
    public async Task Revoking_Should_KeepTheFirstTimestamp_When_ATokenIsRevokedTwice()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);
        var first = await Api.ApiTokens(admin).RevokeRawAsync(issued.Token.Id, Cancellation);
        var revokedAt = (await Identity.ApiTokenAsync(north, issued.Token.Id, Cancellation))?.RevokedAt;

        var second = await Api.ApiTokens(admin).RevokeRawAsync(issued.Token.Id, Cancellation);

        var row = await Identity.ApiTokenAsync(north, issued.Token.Id, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), first.Content);
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), second.Content);
            Assert.That(revokedAt, Is.Not.Null);
            Assert.That(row?.RevokedAt, Is.EqualTo(revokedAt), "the trail reports when it stopped working, not the second click");
        });
    }

    [Test]
    public async Task Revoking_Should_AnswerNotFound_When_TheTokenIsUnknown()
    {
        var response = await Api.ApiTokens(admin).RevokeRawAsync(Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Revoking_Should_Refuse_When_ATestLeadRevokes()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(lead).RevokeRawAsync(issued.Token.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public async Task Isolation_Should_ListNoneOfThem_When_ASiblingCompanysAdminLists()
    {
        await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var listed = await Api.ApiTokens(outsider).ListAsync(Cancellation);

        Assert.That(listed, Is.Empty);
    }

    [Test]
    public async Task Isolation_Should_AnswerNotFoundAndLeaveItLive_When_ASiblingCompanysAdminRevokes()
    {
        var issued = await Api.ApiTokens(admin).IssueAsync(new ApiTokenInput(null, "CI", null, RoleIds.AutomationService), HttpStatusCode.Created, Cancellation);

        var response = await Api.ApiTokens(outsider).RevokeRawAsync(issued.Token.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "indistinguishable from no such token");
        Assert.That((await Identity.ApiTokenAsync(north, issued.Token.Id, Cancellation))?.RevokedAt, Is.Null);
    }
}
