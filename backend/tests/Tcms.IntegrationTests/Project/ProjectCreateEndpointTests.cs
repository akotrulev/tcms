using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>POST /projects</c>: the one write gated at COMPANY scope (<c>project:create</c>, Company Admin and Instance Admin
/// only — not a Manager, not a company-wide Member), checked before the payload; the creator sees the project on the
/// very next request, as its first Manager unless the body names somebody else (034); the project lands in the session's company
/// whatever the body says; every field error lands on its field; and the project is seeded — statuses, the Feature
/// dimension, an audit row — and given a colour when none is sent. Ported from
/// <c>backend/src/test/java/com/tcms/project/ProjectCreateEndpointTest.java</c>; its nested groups (Gate, Visibility,
/// Isolation, Validation, Seeding, Colour) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// <para>Each test has its own Westwind and Eastwind, each with the company defaults and an existing project keyed
/// <c>OLB</c>. Personas: West's Company Admin, a Manager on West's project, a member with no grant, a company-wide
/// Member (the one persona that fails when the gate names the wrong COMPANY-scope key), East's Company Admin, and an
/// Instance Admin with no membership anywhere. The Java's per-test reset of created rows is not needed: nothing is shared.</para>
/// <para><c>Colour.defaultIsDeterministic</c> called <c>Project.defaultColorFor</c> directly; here the same key is
/// created in both companies with no colour and the two answers compared. <c>Gate.everyRoleThatMayCreateMayAlsoRead</c>
/// is the Java's computed catalogue check, unchanged; it reads reference data and passes on either backend already.</para>
/// </remarks>
[TestFixture]
public sealed class ProjectCreateEndpointTests : ApiTest
{
    private const int MaxName = 200;

    private Guid west;
    private Guid east;
    private Guid westExisting;
    private Guid adminId;
    private Guid leadId;
    private string admin = string.Empty;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string companyMember = string.Empty;
    private string eastAdmin = string.Empty;
    private string operatorSession = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        west = await Seed.NamedCompanyAsync("Westwind", Cancellation);
        east = await Seed.NamedCompanyAsync("Eastwind", Cancellation);
        await Seed.CompanyDefaultsAsync(west, Cancellation);
        await Seed.CompanyDefaultsAsync(east, Cancellation);
        westExisting = await Seed.NamedProjectAsync(west, "OLB", "Online Banking", Cancellation);
        await Seed.NamedProjectAsync(east, "OLB", "Online Banking", Cancellation);

        adminId = await Seed.ActiveMemberAsync(west, "create-admin", "A. Admin", Cancellation);
        leadId = await Seed.ActiveMemberAsync(west, "create-lead", "L. Lead", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(west, "create-nogrant", "N. Grant", Cancellation);
        var stakeholderId = await Seed.ActiveMemberAsync(west, "create-stakeholder", "S. Stakeholder", Cancellation);
        var eastAdminId = await Seed.ActiveMemberAsync(east, "create-east", "E. Admin", Cancellation);
        var operatorId = await Seed.LabelledAccountAsync("create-operator", Cancellation);

        await Seed.CompanyGrantAsync(west, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(west, RoleIds.Manager, leadId, westExisting, Cancellation);
        await Seed.CompanyGrantAsync(west, RoleIds.Member, stakeholderId, Cancellation); // 034: was Viewer. A Member on every project: no company key, so still refused.
        await Seed.CompanyGrantAsync(east, RoleIds.CompanyAdmin, eastAdminId, Cancellation);
        await Seed.InstanceAdminAsync(operatorId, Cancellation);

        admin = await IssuedSessionAsync(adminId, west);
        lead = await IssuedSessionAsync(leadId, west);
        noGrant = await IssuedSessionAsync(noGrantId, west);
        companyMember = await IssuedSessionAsync(stakeholderId, west);
        eastAdmin = await IssuedSessionAsync(eastAdminId, east);
        operatorSession = await IssuedSessionAsync(operatorId, west);
    }

    [Test]
    public async Task Gate_Should_CreateWithALocation_When_ACompanyAdminCreates()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, "Cards and SEPA", null, "PAY", "Payments Platform"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
        Assert.That(
            response.Headers?.FirstOrDefault(header => header.Name == "Location")?.Value,
            Is.EqualTo($"/api/v1/projects/{created.Id:D}"));
    }

    [Test]
    public async Task Gate_Should_Create_When_AnInstanceAdminWithNoMembershipCreates()
    {
        var response = await Api.Projects(operatorSession).CreateRawAsync(new ProjectInput(null, null, null, null, "OPS", "Operator Project"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"the SYSTEM term is not behind the company gate: {response.Content}");
    }

    [Test]
    public async Task Gate_Should_GrantNobody_When_AnInstanceAdminWithNoMembershipNamesNoFirstManager()
    {
        var created = await Api.Projects(operatorSession).CreateAsync(
            new ProjectInput(null, null, null, null, "OPS", "Operator Project"), HttpStatusCode.Created, Cancellation);

        var grants = await Api.RoleAssignments(admin).ListAsync(created.Id, Cancellation);

        Assert.That(grants, Is.Empty, "034 D28: a grant for somebody who is no member would count for nothing");
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AManagerRunningAProjectStartsAnother()
    {
        var response = await Api.Projects(lead).CreateRawAsync(new ProjectInput(null, null, null, null, "NEW", "Lead's Project"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
    }

    [Test]
    public async Task Gate_Should_Refuse_When_AMemberHoldsNoGrant()
    {
        var response = await Api.Projects(noGrant).CreateRawAsync(new ProjectInput(null, null, null, null, "NEW", "Nobody's Project"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
    }

    [Test]
    public async Task Gate_Should_KeepTheKeyOutOfTheSentenceAndWriteNothing_When_TheCreateIsRefused()
    {
        var before = await ProjectRows.ProjectCountAsync(west, Cancellation);

        var response = await Api.Projects(lead).CreateRawAsync(new ProjectInput(null, null, null, null, "NEW", "Lead's Project"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        var after = await ProjectRows.ProjectCountAsync(west, Cancellation);
        var audited = await Access.AuditRowsAsync(west, "project.created", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(
                ApiClient.Deserialize<Problem>(response).Detail,
                Is.EqualTo("You do not have permission to create projects in this company."),
                "the sentence names no key; the key travels in Problem.permission (005 C1a)");
            Assert.That(after, Is.EqualTo(before));
            Assert.That(audited, Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_Refuse_When_ACompanyWideMemberCreates()
    {
        var response = await Api.Projects(companyMember).CreateRawAsync(
            new ProjectInput(null, null, null, null, "NEW", "Stakeholder's Project"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"company:read and project:read are not project:create: {response.Content}");
    }

    [Test]
    public async Task Gate_Should_RefuseBeforeReadingThePayload_When_ARefusedCallerSendsATakenKey()
    {
        var response = await Api.Projects(lead).CreateRawAsync(new ProjectInput(null, null, null, null, "OLB", "Second Banking"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"403, not a 400 that confirms the key exists: {response.Content}");
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Projects(string.Empty).CreateRawAsync(new ProjectInput(null, null, null, null, "ANY", "Anything"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Gate_Should_GrantNoRoleCreationWithoutReading_When_TheCatalogueIsSwept()
    {
        var createWithoutRead = await ProjectRows.RolesThatCreateWithoutReadingAsync(Cancellation);
        var creators = await ProjectRows.RolesThatCreateAsync(Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(createWithoutRead, Is.Empty, "a role that creates projects it cannot read would leave the creator blind");
            Assert.That(creators, Is.GreaterThan(0), "the sweep compared something");
        });
    }

    [Test]
    public async Task Visibility_Should_ListTheNewProject_When_TheCreatorListsNext()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var listed = await Api.Projects(admin).ListAsync(Cancellation);

        Assert.That(listed.Select(project => project.Id), Does.Contain(created.Id));
    }

    [Test]
    public async Task Visibility_Should_AnswerOk_When_TheCreatorReadsTheNewProject()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Projects(admin).GetRawAsync(created.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
    }

    [Test]
    public async Task Visibility_Should_ServeTheCreatorAsManager_When_NoFirstManagerIsNamed()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        Assert.That(created.MyRole, Is.EqualTo("Manager"));
    }

    [Test]
    public async Task Visibility_Should_ServeANullRole_When_SomebodyElseIsTheFirstManager()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, leadId, "PAY", "Payments Platform"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("myRole"), "a COMPANY grant labels no single project");
    }

    [Test]
    public async Task Visibility_Should_HideTheNewProject_When_AManagerOfAnotherProjectLooks()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var listed = await Api.Projects(lead).ListAsync(Cancellation);
        var detail = await Api.Projects(lead).GetRawAsync(created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(project => project.Id), Does.Not.Contain(created.Id));
            Assert.That(detail.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "unreachable is 404, never 403");
        });
    }

    [Test]
    public async Task Isolation_Should_HideTheProjectFromTheOtherCompany_When_ItIsCreatedInWest()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var listed = await Api.Projects(eastAdmin).ListAsync(Cancellation);
        var detail = await Api.Projects(eastAdmin).GetRawAsync(created.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Select(project => project.Id), Does.Not.Contain(created.Id));
            Assert.That(detail.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "every project IN THEIR COMPANY");
        });
    }

    [Test]
    public async Task Isolation_Should_AllowOneKeyInBothCompanies_When_EachCreatesIt()
    {
        var inWest = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), Cancellation);
        var inEast = await Api.Projects(eastAdmin).CreateRawAsync(new ProjectInput(null, null, null, null, "PAY", "Payments"), Cancellation);

        Assert.That(
            new[] { inWest.StatusCode, inEast.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Created, HttpStatusCode.Created }),
            "uniqueness is per company");
    }

    [Test]
    public async Task Isolation_Should_LandInTheSessionsCompany_When_TheBodyNamesAnother()
    {
        var response = await Api.Projects(admin).CreateRawAsync($$"""{"key":"SMG","name":"Smuggled","companyId":"{{east:D}}"}""", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
        var westList = await Api.Projects(admin).ListAsync(Cancellation);
        var eastList = await Api.Projects(eastAdmin).ListAsync(Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(westList.Select(project => project.Id), Does.Contain(created.Id));
            Assert.That(eastList.Select(project => project.Id), Does.Not.Contain(created.Id));
        });
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnKey_When_TheCompanyAlreadyUsesIt()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, "OLB", "Second Banking"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"a 400, not a 409: {response.Content}");
        Assert.That(
            ApiClient.FieldErrors(response, "key"),
            Is.EqualTo(new[] { "Another project in this company already uses that key." }));
    }

    [Test]
    public async Task Validation_Should_RefuseAndNotUpperCase_When_TheKeyIsLowerCase()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, "olb", "Lowercase"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var count = await ProjectRows.ProjectCountAsync(west, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "key"), Is.EqualTo(new[] { "Use 2–10 upper-case letters or digits, like OLB." }));
            Assert.That(count, Is.EqualTo(1), "only the seeded project");
        });
    }

    [TestCase("A", TestName = "Validation_Should_RefuseTheKey_When_ItIsOneCharacter")]
    [TestCase("ELEVENCHARS", TestName = "Validation_Should_RefuseTheKey_When_ItIsElevenCharacters")]
    [TestCase("PA-Y", TestName = "Validation_Should_RefuseTheKey_When_ItHoldsAHyphen")]
    [TestCase("PA Y", TestName = "Validation_Should_RefuseTheKey_When_ItHoldsASpace")]
    [TestCase("  ", TestName = "Validation_Should_RefuseTheKey_When_ItIsBlank")]
    public async Task Validation_Should_RefuseTheKey_When_ItBreaksTheFormat(string key)
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, key, "Whatever"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"key '{key}': {response.Content}");
    }

    [Test]
    public async Task Validation_Should_FileAFieldErrorOnName_When_TheNameIsBlank()
    {
        var response = await Api.Projects(admin).CreateRawAsync("""{"key":"PAY","name":"   "}""", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.FieldErrors(response, "name"), Is.EqualTo(new[] { "Enter a project name." }));
    }

    [Test]
    public async Task Validation_Should_NameBothFields_When_KeyAndNameAreBothWrong()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, "bad key", string.Empty), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "key"), Is.Not.Empty, response.Content);
            Assert.That(ApiClient.FieldErrors(response, "name"), Is.Not.Empty, response.Content);
        });
    }

    [Test]
    public async Task Validation_Should_RefuseNotTruncate_When_TheNameIsOverTheCeiling()
    {
        var response = await Api.Projects(admin).CreateRawAsync(
            new ProjectInput(null, null, null, null, "PAY", new string('N', MaxName + 1)), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
    }

    [Test]
    public async Task Validation_Should_StoreNull_When_TheDescriptionIsBlank()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, "   ", null, "PAY", "Payments"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.That(new ServedJson(response.Content!).NullNames(), Does.Contain("description"), "absence, not whitespace");
    }

    [Test]
    public async Task Validation_Should_WriteNoProjectAndNoAuditRow_When_TheCreateIsInvalid()
    {
        var before = await ProjectRows.ProjectCountAsync(west, Cancellation);

        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, null, null, "olb", "Lowercase"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var after = await ProjectRows.ProjectCountAsync(west, Cancellation);
        var audited = await Access.AuditRowsAsync(west, "project.created", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(before));
            Assert.That(audited, Is.Empty);
        });
    }

    [Test]
    public async Task Seeding_Should_GiveTheSevenStatuses_When_AProjectIsCreated()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var statuses = await Api.Projects(admin).StatusesAsync(created.Id, Cancellation);

        Assert.That(
            statuses.Select(status => status.Name),
            Is.EqualTo(new[] { "Passed", "Failed", "Blocked", "Skipped", "Retest", "Untested", "WIP" }),
            "the ones provision-company seeds");
    }

    [Test]
    public async Task Seeding_Should_OfferTheFeatureDimensionBesideTheCompanys_When_AProjectIsCreated()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", "Payments Platform"), HttpStatusCode.Created, Cancellation);

        var dimensions = await Api.Classification(admin).DimensionsAsync(created.Id, Cancellation);

        Assert.That(
            dimensions.Select(dimension => dimension.Key),
            Is.SupersetOf(new[] { "feature", "test_type", "test_level", "execution_phase" }));
    }

    [Test]
    public async Task Seeding_Should_AnswerTheContractsProjectWithoutCompanyId_When_AProjectIsCreated()
    {
        var response = await Api.Projects(admin).CreateRawAsync(new ProjectInput(null, null, "Cards and SEPA", null, "PAY", "Payments Platform"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var created = ApiClient.Deserialize<Tcms.Http.Contract.Project>(response);
        Assert.Multiple(() =>
        {
            Assert.That(created.Key, Is.EqualTo("PAY"));
            Assert.That(created.Name, Is.EqualTo("Payments Platform"));
            Assert.That(created.Description, Is.EqualTo("Cards and SEPA"));
            Assert.That(created.Archived, Is.False, "a project is not born retired");
            Assert.That(created.CaseCount, Is.Zero);
            Assert.That(new ServedJson(response.Content!).Names(), Does.Not.Contain("companyId"));
        });
    }

    [Test]
    public async Task Seeding_Should_AuditTheCreateWithTheNameIntact_When_TheNameWouldBreakNaiveJson()
    {
        const string awkward = "Acme \"Retail\" \\ Wealth";
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "PAY", awkward), HttpStatusCode.Created, Cancellation);

        var rows = await Access.AuditRowsAsync(west, "project.created", Cancellation);
        var targetTypes = await ProjectRows.AuditTargetTypesAsync(west, "project.created", Cancellation);

        Assert.That(rows, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(rows[0].TargetIds, Is.EqualTo(new[] { created.Id }));
            Assert.That(targetTypes, Is.EqualTo(new[] { "project" }));
            Assert.That(rows[0].ActorUserId, Is.EqualTo(adminId));
            Assert.That(rows[0].ProjectId, Is.EqualTo(created.Id));
            Assert.That(rows[0].Changes.GetValueOrDefault("name"), Is.EqualTo(awkward), "escaped, not concatenated");
        });
    }

    [Test]
    public async Task Colour_Should_AssignOneOfTheEight_When_NoneIsSent()
    {
        var created = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "CLR", "Colourless"), HttpStatusCode.Created, Cancellation);

        Assert.That(Enum.IsDefined(created.Color), Is.True, $"served {created.Color}");
    }

    [Test]
    public async Task Colour_Should_AssignTheSameColour_When_TheSameKeyIsCreatedTwice()
    {
        var inWest = await Api.Projects(admin).CreateAsync(new ProjectInput(null, null, null, null, "CLR", "Colourless"), HttpStatusCode.Created, Cancellation);
        var inEast = await Api.Projects(eastAdmin).CreateAsync(new ProjectInput(null, null, null, null, "CLR", "Colourless"), HttpStatusCode.Created, Cancellation);

        Assert.That(inEast.Color, Is.EqualTo(inWest.Color), "the default is deterministic from the key");
    }

    [Test]
    public async Task Colour_Should_KeepTheColour_When_OneIsSent()
    {
        var created = await Api.Projects(admin).CreateAsync(
            new ProjectInput(null, ProjectColor.Project7, null, null, "CLS", "Coloured"), HttpStatusCode.Created, Cancellation);

        Assert.That(created.Color, Is.EqualTo(ProjectColor.Project7));
    }

    [Test]
    public async Task Colour_Should_FileAFieldErrorAndCreateNothing_When_TheColourIsUnknown()
    {
        var before = await ProjectRows.ProjectCountAsync(west, Cancellation);

        var response = await Api.Projects(admin).CreateRawAsync("""{"key":"CLB","name":"Badly coloured","color":"#ff0000"}""", Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        var after = await ProjectRows.ProjectCountAsync(west, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.FieldErrors(response, "color"), Is.Not.Empty, response.Content);
            Assert.That(after, Is.EqualTo(before));
        });
    }
}
