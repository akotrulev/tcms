using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// The classification vocabulary's writes under <c>/projects/{id}/classification/values</c>. The permission is the
/// dimension's: a Test Lead fills their project's Feature tree (<c>project:settings</c>) and is refused the company's
/// Test Type (<c>company:vocabulary</c>), on create, edit and retire alike; a dimension the caller cannot address is a
/// bodiless <c>404</c>. A parent from another dimension or another project is a field error; names are unique per
/// parent, case-insensitively, among live values; an edit renames without moving or changing axis; a retire is soft,
/// refused (<c>409</c>) while children live, and not repeatable. Ported from
/// <c>backend/src/test/java/com/tcms/project/ClassificationValueWriteEndpointTest.java</c>; its nested groups (Gate,
/// Create, Uniqueness, Edit, Retire) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own Acme (Online Banking, Mobile App) and Umbra (its own Online Banking), each with the company
/// and project defaults. Personas: a Test Lead and a Test Engineer on Banking, Acme's Company Admin, a member with no
/// grant. The dimension and the seeded <c>Functional</c> value are read from the rows the seed functions wrote, where
/// the Java read them from <c>GET /classification</c>, so a test's first request is its subject.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ClassificationValueWriteEndpointTests : BothBackendsTest
{
    private Guid acme;
    private Guid banking;
    private Guid mobile;
    private Guid featureDimension;
    private Guid testTypeDimension;
    private Guid mobileFeature;
    private ClassificationInputs inputs = new(Guid.Empty, Guid.Empty);
    private string lead = string.Empty;
    private string admin = string.Empty;
    private string engineer = string.Empty;
    private string noGrant = string.Empty;

    [SetUp]
    public async Task SeedTheVocabularies()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        var umbra = await Seed.NamedCompanyAsync("Umbra", Cancellation);
        banking = await Seed.NamedProjectAsync(acme, "VAOLB", "Online Banking", Cancellation);
        mobile = await Seed.NamedProjectAsync(acme, "VAMOB", "Mobile App", Cancellation);
        var foreign = await Seed.NamedProjectAsync(umbra, "VUOLB", "Online Banking", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.CompanyDefaultsAsync(umbra, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, banking, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, mobile, Cancellation);
        await Seed.ProjectDefaultsAsync(umbra, foreign, Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "voc-lead", "L. Lead", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(acme, "voc-admin", "A. Admin", Cancellation);
        var engineerId = await Seed.ActiveMemberAsync(acme, "voc-engineer", "E. Engineer", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(acme, "voc-nogrant", "N. Grant", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, banking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineerId, banking, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);

        featureDimension = await ProjectRows.DimensionIdAsync(acme, banking, "feature", Cancellation);
        testTypeDimension = await ProjectRows.DimensionIdAsync(acme, banking, "test_type", Cancellation);
        mobileFeature = await ProjectRows.DimensionIdAsync(acme, mobile, "feature", Cancellation);
        inputs = new ClassificationInputs(featureDimension, testTypeDimension);

        lead = await IssuedSessionAsync(leadId, acme);
        admin = await IssuedSessionAsync(adminId, acme);
        engineer = await IssuedSessionAsync(engineerId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
    }

    [Test]
    public async Task Gate_Should_Create_When_ATestLeadFillsTheirProjectsFeatureTree()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("Payments"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test]
    public async Task Gate_Should_RefuseWithASentence_When_ATestLeadAddsATestType()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.TestType("Chaos monkey"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"the company's vocabulary, not the project's: {response.Content}");
        Assert.That(response.Content, Does.Contain("permission"), "a refusal with a sentence");
    }

    [Test]
    public async Task Gate_Should_Create_When_ACompanyAdminAddsATestType()
    {
        var response = await Api.Classification(admin).CreateValueRawAsync(banking, inputs.TestType("Chaos"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"company:vocabulary's first consumer: {response.Content}");
    }

    [Test]
    public async Task Gate_Should_RefuseBothAndStillServeTheRead_When_ATestEngineerWrites()
    {
        var feature = await Api.Classification(engineer).CreateValueRawAsync(banking, inputs.Feature("Ledger"), Cancellation);
        var testType = await Api.Classification(engineer).CreateValueRawAsync(banking, inputs.TestType("Ledger"), Cancellation);
        var read = await Api.Classification(engineer).DimensionsRawAsync(banking, Cancellation);

        Assert.That(
            new[] { feature.StatusCode, testType.StatusCode, read.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.OK }),
            "reading is not editing, and the 403 is the write gate, not a broken route");
    }

    [Test]
    public async Task Gate_Should_AnswerNotFound_When_AMemberHoldsNoGrant()
    {
        var response = await Api.Classification(noGrant).CreateValueRawAsync(banking, inputs.Feature("Ledger"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "they may not know it exists");
    }

    [Test]
    public async Task Gate_Should_AnswerNotFound_When_TheDimensionIsAnotherProjects()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(
            banking, new ClassificationValueInput(null, mobileFeature, "Ledger", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(mobileFeature, Is.Not.EqualTo(featureDimension), "the sibling dimension exists");
        });
    }

    [Test]
    public async Task Gate_Should_AnswerABodilessNotFound_When_TheDimensionNamesNothing()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(
            banking, new ClassificationValueInput(null, Ids.NewId(), "Ledger", null), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), response.Content);
            Assert.That(response.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Classification(string.Empty).CreateValueRawAsync(banking, inputs.Feature("Ledger"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Create_Should_ServeTheChildUnderItsParent_When_TheNextReadComes()
    {
        var parent = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Cards"), HttpStatusCode.Created, Cancellation);
        var child = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Chargebacks", parent.Id), HttpStatusCode.Created, Cancellation);

        var feature = await Api.Classification(lead).DimensionAsync(banking, "feature", Cancellation);

        var servedParent = feature.Values.Single(value => value.Id == parent.Id);
        var servedChild = feature.Values.Single(value => value.Id == child.Id);
        Assert.Multiple(() =>
        {
            Assert.That(servedChild.Name, Is.EqualTo("Chargebacks"));
            Assert.That(servedChild.ParentId, Is.EqualTo(parent.Id));
            Assert.That(servedChild.Path, Does.StartWith(servedParent.Path + "."), "a child's path nests under its parent's");
        });
    }

    [Test]
    public async Task Create_Should_DeriveAValidPathFromTheId_When_TheNameHasNoAsciiLetters()
    {
        var created = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("支付"), HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(created.Path, Does.Match("^v[0-9a-f]{32}$"), "an id-derived ltree label");
            Assert.That(created.Name, Is.EqualTo("支付"), "the name is untouched");
        });
    }

    [Test]
    public async Task Create_Should_FileAFieldErrorOnParentId_When_TheParentIsOnAnotherAxis()
    {
        var functional = await ProjectRows.ValueIdAsync(acme, testTypeDimension, "Functional", Cancellation);

        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("Ledger", functional), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "parentId" }));
    }

    [Test]
    public async Task Create_Should_RefuseInTheSameSentence_When_TheParentIsInASiblingProjectsTree()
    {
        var theirs = await Api.Classification(admin).CreateValueAsync(
            mobile, new ClassificationValueInput(null, mobileFeature, "Their Feature", null), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("Ledger", theirs.Id), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(
            ApiClient.FieldErrors(response, "parentId"),
            Is.EqualTo(new[] { "That value is not in this dimension." }),
            "told apart, the caller learns their guessed id is real somewhere else");
    }

    [Test]
    public async Task Create_Should_FileAFieldErrorOnName_When_TheNameIsBlank()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("   "), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "name" }));
    }

    [Test]
    public async Task Create_Should_FileAFieldErrorOnName_When_TheNameIsOver150Characters()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature(new string('x', 151)), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "name" }));
    }

    [Test]
    public async Task Create_Should_Create_When_TheNameIsExactly150Characters()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature(new string('x', 150)), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), $"150 is inclusive: {response.Content}");
    }

    [Test]
    public async Task Create_Should_FileAFieldErrorOnColor_When_TheColourIsNotSixHexDigits()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(
            banking, new ClassificationValueInput("red", featureDimension, "Tinted", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "color" }));
    }

    [Test]
    public async Task Create_Should_Create_When_TheColourIsSixHexDigits()
    {
        var response = await Api.Classification(lead).CreateValueRawAsync(
            banking, new ClassificationValueInput("#b7791f", featureDimension, "Tinted ok", null), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
    }

    [Test]
    public async Task Uniqueness_Should_FileAFieldErrorOnName_When_ASiblingHasTheNameInAnyCase()
    {
        await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Statements"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("sTaTeMeNtS"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "name" }));
    }

    [Test]
    public async Task Uniqueness_Should_AllowTheName_When_ItRepeatsUnderAnotherParent()
    {
        var payments = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Pay"), HttpStatusCode.Created, Cancellation);
        var billing = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Bill"), HttpStatusCode.Created, Cancellation);

        var underPayments = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("Refunds", payments.Id), Cancellation);
        var underBilling = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("Refunds", billing.Id), Cancellation);

        Assert.That(
            new[] { underPayments.StatusCode, underBilling.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Created, HttpStatusCode.Created }),
            "one name per parent, not per dimension");
    }

    [Test]
    public async Task Uniqueness_Should_FreeTheName_When_TheValueIsRetired()
    {
        var ghost = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Ghost"), HttpStatusCode.Created, Cancellation);
        var retired = await Api.Classification(lead).RetireValueRawAsync(banking, ghost.Id, Cancellation);

        var response = await Api.Classification(lead).CreateValueRawAsync(banking, inputs.Feature("ghost"), Cancellation);

        Assert.That(
            new[] { retired.StatusCode, response.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.Created }),
            response.Content);
    }

    [Test]
    public async Task Edit_Should_RenameAndKeepThePath_When_TheNameChanges()
    {
        var created = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Onboarding"), HttpStatusCode.Created, Cancellation);

        var renamed = await Api.Classification(lead).UpdateValueAsync(banking, created.Id, inputs.Feature("Sign-up"), HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(renamed.Name, Is.EqualTo("Sign-up"));
            Assert.That(renamed.Path, Is.EqualTo(created.Path), "a rename is a field assignment, not a subtree rewrite");
        });
    }

    [Test]
    public async Task Edit_Should_Accept_When_TheValueKeepsItsOwnName()
    {
        var created = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Settlement"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).UpdateValueRawAsync(banking, created.Id, inputs.Feature("Settlement"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"a value does not collide with itself: {response.Content}");
    }

    [Test]
    public async Task Edit_Should_FileAFieldErrorOnParentId_When_TheParentDiffers()
    {
        var parent = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Treasury"), HttpStatusCode.Created, Cancellation);
        var value = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("FX"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).UpdateValueRawAsync(banking, value.Id, inputs.Feature("FX", parent.Id), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"refused, not silently dropped: {response.Content}");
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "parentId" }));
    }

    [Test]
    public async Task Edit_Should_FileAFieldErrorOnDimensionId_When_TheDimensionDiffers()
    {
        var value = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Reconciliation"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).UpdateValueRawAsync(banking, value.Id, inputs.TestType("Reconciliation"), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Is.EqualTo(new[] { "dimensionId" }));
    }

    [Test]
    public async Task Edit_Should_NeedTheCompanyPermission_When_TheValueIsCompanyLevel()
    {
        var value = await Api.Classification(admin).CreateValueAsync(banking, inputs.TestType("Soak"), HttpStatusCode.Created, Cancellation);

        var byTheLead = await Api.Classification(lead).UpdateValueRawAsync(banking, value.Id, inputs.TestType("Soak testing"), Cancellation);
        var byTheAdmin = await Api.Classification(admin).UpdateValueRawAsync(banking, value.Id, inputs.TestType("Soak testing"), Cancellation);

        Assert.That(
            new[] { byTheLead.StatusCode, byTheAdmin.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Forbidden, HttpStatusCode.OK }),
            byTheAdmin.Content);
    }

    [Test]
    public async Task Retire_Should_HideTheValue_When_ALeafIsRetired()
    {
        var value = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Deprecated"), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).RetireValueRawAsync(banking, value.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NoContent), response.Content);
        var feature = await Api.Classification(lead).DimensionAsync(banking, "feature", Cancellation);
        Assert.That(feature.Values.Select(served => served.Id), Does.Not.Contain(value.Id));
    }

    [Test]
    public async Task Retire_Should_RefuseNamingTheCount_When_TheValueHasLiveChildren()
    {
        var parent = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Lending"), HttpStatusCode.Created, Cancellation);
        await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Mortgages", parent.Id), HttpStatusCode.Created, Cancellation);
        await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Overdrafts", parent.Id), HttpStatusCode.Created, Cancellation);

        var response = await Api.Classification(lead).RetireValueRawAsync(banking, parent.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), response.Content);
        var children = ApiClient.FieldErrors(response, "children");
        Assert.That(children, Has.Count.EqualTo(1), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(children[0], Does.StartWith("2 values sit under this one."), "a sentence carrying the count, §149");
            Assert.That(children[0], Does.Contain("Retire those first"));
        });
    }

    [Test]
    public async Task Retire_Should_LetTheParentGo_When_ItsChildrenAreRetiredFirst()
    {
        var parent = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Insurance"), HttpStatusCode.Created, Cancellation);
        var child = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Motor", parent.Id), HttpStatusCode.Created, Cancellation);

        var childRetired = await Api.Classification(lead).RetireValueRawAsync(banking, child.Id, Cancellation);
        var parentRetired = await Api.Classification(lead).RetireValueRawAsync(banking, parent.Id, Cancellation);

        Assert.That(
            new[] { childRetired.StatusCode, parentRetired.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.NoContent }),
            "the refusal is about children and nothing else");
    }

    [Test]
    public async Task Retire_Should_AnswerNotFound_When_TheValueIsAlreadyRetired()
    {
        var value = await Api.Classification(lead).CreateValueAsync(banking, inputs.Feature("Twice"), HttpStatusCode.Created, Cancellation);

        var first = await Api.Classification(lead).RetireValueRawAsync(banking, value.Id, Cancellation);
        var second = await Api.Classification(lead).RetireValueRawAsync(banking, value.Id, Cancellation);

        Assert.That(
            new[] { first.StatusCode, second.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NoContent, HttpStatusCode.NotFound }),
            "no second success for a delete this request did not perform");
    }

    [Test]
    public async Task Retire_Should_NeedTheCompanyPermission_When_TheValueIsCompanyLevel()
    {
        var value = await Api.Classification(admin).CreateValueAsync(banking, inputs.TestType("Fuzz"), HttpStatusCode.Created, Cancellation);

        var byTheLead = await Api.Classification(lead).RetireValueRawAsync(banking, value.Id, Cancellation);
        var byTheAdmin = await Api.Classification(admin).RetireValueRawAsync(banking, value.Id, Cancellation);

        Assert.That(
            new[] { byTheLead.StatusCode, byTheAdmin.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Forbidden, HttpStatusCode.NoContent }),
            byTheAdmin.Content);
    }
}
