using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>GET /projects/{id}/classification</c> and <c>/statuses</c>, the project's two vocabularies. Classification is the
/// union of the company's three locked dimensions and the project's own Feature tree — named, not counted — each with
/// its own shape flags, values in seed order, retired values gone, a sibling project's and another company's rows
/// absent. Statuses are per project, ordered by position, with <c>kind</c> stored rather than inferred. Both sit behind
/// the company and the grant gates, with the three unreachable cases a bodiless <c>404</c> alike. Ported from
/// <c>backend/src/test/java/com/tcms/project/ProjectConfigurationEndpointTest.java</c>; its nested groups
/// (Classification, Statuses, Gates) are the name prefixes' subjects here.
/// </summary>
/// <remarks>
/// Each test has its own Acme (Online Banking, Mobile App) and Umbra (Online Banking), all seeded by the seed functions so
/// every name matches across the boundary. Banking carries a two-level Feature tree (<c>Payments</c> → <c>Refunds</c>),
/// a retired <c>Legacy Onboarding</c>, and the project-added status "Passed with comment" (kind <c>PASSED</c>, not a pass,
/// position 7). Personas: a Test Lead on Banking, a member with no grant, Acme's Company Admin, Umbra's Test Engineer.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ProjectConfigurationEndpointTests : BothBackendsTest
{
    private static readonly string[] AllFourDimensions = ["test_type", "test_level", "execution_phase", "feature"];

    private Guid acmeBanking;
    private Guid acmeMobile;
    private Guid umbraBanking;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheVocabularies()
    {
        var acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        var umbra = await Seed.NamedCompanyAsync("Umbra", Cancellation);
        acmeBanking = await Seed.NamedProjectAsync(acme, "CAOLB", "Online Banking", Cancellation);
        acmeMobile = await Seed.NamedProjectAsync(acme, "CAMOB", "Mobile App", Cancellation);
        umbraBanking = await Seed.NamedProjectAsync(umbra, "CUOLB", "Online Banking", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.CompanyDefaultsAsync(umbra, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, acmeBanking, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, acmeMobile, Cancellation);
        await Seed.ProjectDefaultsAsync(umbra, umbraBanking, Cancellation);

        var payments = await Seed.FeatureValueAsync(acme, acmeBanking, null, "Payments", "Payments", "#334455", 0, false, Cancellation);
        await Seed.FeatureValueAsync(acme, acmeBanking, payments, "Refunds", "Payments.Refunds", null, 1, false, Cancellation);
        await Seed.FeatureValueAsync(acme, acmeBanking, null, "Legacy Onboarding", "Legacy_Onboarding", null, 2, true, Cancellation);
        await Seed.CaseStatusAsync(
            acme, acmeBanking, new CaseStatusRow("Passed with comment", "PASSED", "#4d7c5f", true, false, 7), Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "conf-lead", "L. Lead", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(acme, "conf-nogrant", "N. Grant", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(acme, "conf-admin", "A. Admin", Cancellation);
        var outsiderId = await Seed.ActiveMemberAsync(umbra, "conf-outsider", "O. Engineer", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, acmeBanking, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsiderId, umbraBanking, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
        admin = await IssuedSessionAsync(adminId, acme);
        outsider = await IssuedSessionAsync(outsiderId, umbra);
    }

    [Test]
    public async Task Classification_Should_ServeAllFourDimensions_When_TheProjectAlsoHasItsOwn()
    {
        var dimensions = await Api.Classification(lead).DimensionsAsync(acmeBanking, Cancellation);

        Assert.That(dimensions.Select(dimension => dimension.Key), Is.EqualTo(AllFourDimensions), "the company's three and the project's Feature");
    }

    [Test]
    public async Task Classification_Should_LockTheCompanysAndNotTheFeature_When_Served()
    {
        var testType = await Api.Classification(lead).DimensionAsync(acmeBanking, "test_type", Cancellation);
        var feature = await Api.Classification(lead).DimensionAsync(acmeBanking, "feature", Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(testType.Locked, Is.True, "locked keeps a client's projects comparable");
            Assert.That(feature.Locked, Is.False, "a Feature tree is meant to be edited");
        });
    }

    [Test]
    public async Task Classification_Should_CarryShapeFlagsPerDimension_When_Served()
    {
        var dimensions = await Api.Classification(lead).DimensionsAsync(acmeBanking, Cancellation);

        var byKey = dimensions.ToDictionary(dimension => dimension.Key);
        Assert.Multiple(() =>
        {
            Assert.That(byKey["test_type"].Cardinality, Is.EqualTo(ClassificationDimensionCardinality.SINGLE));
            Assert.That(byKey["execution_phase"].Cardinality, Is.EqualTo(ClassificationDimensionCardinality.MULTI), "Smoke and Regression at once");
            Assert.That(byKey["test_type"].Hierarchical, Is.False);
            Assert.That(byKey["feature"].Hierarchical, Is.True);
        });
    }

    [Test]
    public async Task Classification_Should_KeepTheSeedOrder_When_ValuesAreServed()
    {
        var testType = await Api.Classification(lead).DimensionAsync(acmeBanking, "test_type", Cancellation);

        Assert.That(
            testType.Values.Select(value => value.Name),
            Is.EqualTo(new[] { "Functional", "Performance", "Security", "Usability", "Accessibility", "Compatibility", "Localization", "Recovery" }),
            "position, not name");
    }

    [Test]
    public async Task Classification_Should_ServeAnEmptyArray_When_ADimensionHasNoValues()
    {
        var response = await Api.Classification(admin).DimensionsRawAsync(acmeMobile, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var feature = ApiClient.Deserialize<List<ClassificationDimension>>(response).Single(dimension => dimension.Key == "feature");
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).NamesOfItemKeyed("feature"), Does.Contain("values"), "never absent");
            Assert.That(feature.Values, Is.Not.Null.And.Empty, "never null");
        });
    }

    [Test]
    public async Task Classification_Should_CarryParentIdAndPath_When_AFeatureHasAChild()
    {
        var feature = await Api.Classification(lead).DimensionAsync(acmeBanking, "feature", Cancellation);

        var root = feature.Values.Single(value => value.Name == "Payments");
        var child = feature.Values.Single(value => value.Name == "Refunds");
        Assert.Multiple(() =>
        {
            Assert.That(root.ParentId, Is.Null, "a root has no parent");
            Assert.That(child.ParentId, Is.EqualTo(root.Id));
            Assert.That(child.Path, Is.EqualTo("Payments.Refunds"), "descendant matching reads the path (§6q)");
            Assert.That(root.Color, Is.EqualTo("#334455"));
        });
    }

    [Test]
    public async Task Classification_Should_LeaveOutTheRetiredValue_When_Served()
    {
        var feature = await Api.Classification(lead).DimensionAsync(acmeBanking, "feature", Cancellation);

        Assert.That(feature.Values.Select(value => value.Name), Is.EqualTo(new[] { "Payments", "Refunds" }), "Legacy Onboarding is retired");
    }

    [Test]
    public async Task Classification_Should_LeaveOutTheSiblingsFeature_When_BothShareTheKey()
    {
        var mobileFeature = await Api.Classification(admin).DimensionAsync(acmeMobile, "feature", Cancellation);

        var banking = await Api.Classification(admin).DimensionsAsync(acmeBanking, Cancellation);

        Assert.That(banking.Select(dimension => dimension.Id), Does.Not.Contain(mobileFeature.Id), "only the id tells the two apart");
    }

    [Test]
    public async Task CrossCompany_Should_ServeDifferentRows_When_TheOtherClientsVocabularyIsIdenticallyNamed()
    {
        var acmes = await Api.Classification(lead).DimensionsAsync(acmeBanking, Cancellation);
        var umbras = await Api.Classification(outsider).DimensionsAsync(umbraBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(umbras.Select(dimension => dimension.Key), Is.EqualTo(AllFourDimensions), "the other side is populated");
            Assert.That(acmes.Select(dimension => dimension.Id), Is.Not.Empty);
            Assert.That(acmes.Select(dimension => dimension.Id).Intersect(umbras.Select(dimension => dimension.Id)), Is.Empty, "company_id is all that separates them");
        });
    }

    [Test]
    public async Task Classification_Should_ServeEveryRequiredField_When_TheFeatureIsRead()
    {
        var response = await Api.Classification(lead).DimensionsRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(response.Content!);
        Assert.Multiple(() =>
        {
            Assert.That(
                served.NamesOfItemKeyed("feature"),
                Is.SupersetOf(new[] { "id", "key", "name", "cardinality", "hierarchical", "locked", "values" }),
                "ClassificationDimension's required list");
            Assert.That(served.NestedItemNames("values"), Is.SupersetOf(new[] { "id", "name", "path" }), "ClassificationValue's required list");
        });
    }

    [Test]
    public async Task Classification_Should_ServeNoCompanyOrProjectId_When_Served()
    {
        var response = await Api.Classification(lead).DimensionsRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var served = new ServedJson(response.Content!);
        Assert.Multiple(() =>
        {
            Assert.That(served.ItemNames(), Does.Not.Contain("companyId"));
            Assert.That(served.ItemNames(), Does.Not.Contain("projectId"), "the field an author would try to send");
            Assert.That(served.NestedItemNames("values"), Does.Not.Contain("companyId"));
        });
    }

    [Test]
    public async Task Statuses_Should_ServeTheSevenThenTheProjectsOwn_When_OrderedByPosition()
    {
        var statuses = await Api.Projects(lead).StatusesAsync(acmeBanking, Cancellation);

        Assert.That(
            statuses.Select(status => status.Name),
            Is.EqualTo(new[] { "Passed", "Failed", "Blocked", "Skipped", "Retest", "Untested", "WIP", "Passed with comment" }));
    }

    [Test]
    public async Task Statuses_Should_ServeTheStoredKind_When_TheNameSaysNothing()
    {
        var statuses = await Api.Projects(lead).StatusesAsync(acmeBanking, Cancellation);

        var custom = statuses.Single(status => status.Name == "Passed with comment");
        Assert.Multiple(() =>
        {
            Assert.That(custom.Kind, Is.EqualTo(StatusKind.PASSED));
            Assert.That(custom.CountsAsPass, Is.False, "countsAsPass is separate from kind on purpose");
        });
    }

    [Test]
    public async Task Statuses_Should_KeepFinalAndPassIndependent_When_Served()
    {
        var statuses = await Api.Projects(lead).StatusesAsync(acmeBanking, Cancellation);

        var byName = statuses.ToDictionary(status => status.Name);
        Assert.Multiple(() =>
        {
            Assert.That(byName["Passed"].CountsAsPass, Is.True);
            Assert.That(byName["Passed"].IsFinal, Is.True);
            Assert.That(byName["Retest"].IsFinal, Is.False, "a Retest is still owed a verdict");
            Assert.That(byName["Failed"].CountsAsPass, Is.False);
        });
    }

    [Test]
    public async Task Statuses_Should_ServeAColourOnEveryStatus_When_TheColumnAllowsNull()
    {
        var response = await Api.Projects(lead).StatusesRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var statuses = ApiClient.Deserialize<List<CaseStatus>>(response);
        Assert.That(statuses.Select(status => status.Color), Has.None.Null, "CaseStatus.color is required by the contract");
    }

    [Test]
    public async Task Statuses_Should_ServeOnlyThisProjects_When_ASiblingHasItsOwnSeven()
    {
        var mobile = await Api.Projects(admin).StatusesAsync(acmeMobile, Cancellation);
        var banking = await Api.Projects(admin).StatusesAsync(acmeBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(mobile, Has.Count.EqualTo(7), "the sibling is populated");
            Assert.That(banking.Select(status => status.Id).Intersect(mobile.Select(status => status.Id)), Is.Empty, "statuses are per project");
        });
    }

    [Test]
    public async Task CrossCompany_Should_ServeDifferentStatusRows_When_TheOtherClientsAreIdenticallyNamed()
    {
        var acmes = await Api.Projects(lead).StatusesAsync(acmeBanking, Cancellation);
        var umbras = await Api.Projects(outsider).StatusesAsync(umbraBanking, Cancellation);

        Assert.That(acmes.Select(status => status.Id).Intersect(umbras.Select(status => status.Id)), Is.Empty);
    }

    [Test]
    public async Task Statuses_Should_ServeEveryRequiredFieldAndNoCompanyOrProjectId_When_Served()
    {
        var response = await Api.Projects(lead).StatusesRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var names = new ServedJson(response.Content!).ItemNames();
        Assert.Multiple(() =>
        {
            Assert.That(names, Is.SupersetOf(new[] { "id", "name", "kind", "color", "countsAsPass", "isFinal" }), "CaseStatus's required list");
            Assert.That(names, Does.Not.Contain("companyId"));
            Assert.That(names, Does.Not.Contain("projectId"));
        });
    }

    [Test]
    public async Task Gates_Should_AnswerNotFoundOnBoth_When_AMemberHoldsNoGrant()
    {
        var classification = await Api.Classification(noGrant).DimensionsRawAsync(acmeBanking, Cancellation);
        var statuses = await Api.Projects(noGrant).StatusesRawAsync(acmeBanking, Cancellation);

        Assert.That(
            new[] { classification.StatusCode, statuses.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
            "membership conveys no vocabulary");
    }

    [Test]
    public async Task Gates_Should_AnswerOkOnBoth_When_TheCallerHoldsAGrant()
    {
        var classification = await Api.Classification(lead).DimensionsRawAsync(acmeBanking, Cancellation);
        var statuses = await Api.Projects(lead).StatusesRawAsync(acmeBanking, Cancellation);

        Assert.That(
            new[] { classification.StatusCode, statuses.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.OK, HttpStatusCode.OK }),
            "the refusal above is the gate, not a broken route");
    }

    [Test]
    public async Task Gates_Should_AnswerNotFoundOnBoth_When_TheProjectIsUngrantedInTheCallersCompany()
    {
        var classification = await Api.Classification(lead).DimensionsRawAsync(acmeMobile, Cancellation);
        var statuses = await Api.Projects(lead).StatusesRawAsync(acmeMobile, Cancellation);

        Assert.That(
            new[] { classification.StatusCode, statuses.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
            "not 403");
    }

    [Test]
    public async Task Gates_Should_AnswerAlikeAndBodiless_When_TheClassificationIsUngrantedForeignOrAbsent()
    {
        var ungranted = await Api.Classification(lead).DimensionsRawAsync(acmeMobile, Cancellation);
        var foreign = await Api.Classification(lead).DimensionsRawAsync(umbraBanking, Cancellation);
        var absent = await Api.Classification(lead).DimensionsRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { ungranted.StatusCode, foreign.StatusCode, absent.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound }),
                "told apart, the answer probes another client's tenancy (§6t)");
            Assert.That(foreign.Content, Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(absent.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_AnswerAlikeAndBodiless_When_TheStatusesAreUngrantedForeignOrAbsent()
    {
        var ungranted = await Api.Projects(lead).StatusesRawAsync(acmeMobile, Cancellation);
        var foreign = await Api.Projects(lead).StatusesRawAsync(umbraBanking, Cancellation);
        var absent = await Api.Projects(lead).StatusesRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(
                new[] { ungranted.StatusCode, foreign.StatusCode, absent.StatusCode },
                Is.EqualTo(new[] { HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound }));
            Assert.That(foreign.Content, Is.Empty);
            Assert.That(absent.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_ReachEveryProjectOfTheCompanyOnly_When_TheGrantIsCompanyScoped()
    {
        var banking = await Api.Classification(admin).DimensionsRawAsync(acmeBanking, Cancellation);
        var mobile = await Api.Classification(admin).DimensionsRawAsync(acmeMobile, Cancellation);
        var foreign = await Api.Classification(admin).DimensionsRawAsync(umbraBanking, Cancellation);

        Assert.That(
            new[] { banking.StatusCode, mobile.StatusCode, foreign.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotFound }),
            "every project in the company the grant covers");
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorizedOnBoth_When_TheCallerIsAnonymous()
    {
        var classification = await Api.Classification(string.Empty).DimensionsRawAsync(acmeBanking, Cancellation);
        var statuses = await Api.Projects(string.Empty).StatusesRawAsync(acmeBanking, Cancellation);

        Assert.That(
            new[] { classification.StatusCode, statuses.StatusCode },
            Is.EqualTo(new[] { HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized }));
    }
}
