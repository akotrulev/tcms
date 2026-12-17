using System.Net;
using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>GET /projects/{projectId}/suites</c> and <c>GET /projects/{projectId}/suites/{suiteId}</c> — the flat suite list and one
/// suite, behind the project gate. Ported from <c>backend/src/test/java/com/tcms/repository/SuiteEndpointTest.java</c>.
/// </summary>
/// <remarks>
/// <para>
/// What the Java class caught, none of it dramatic: a <c>caseCount</c> that rolls a subtree up (a suite is flat, so the
/// number is its own membership — filed ∪ added ∪ tagged, deduped); an endpoint gated on the company only, which hands a
/// member granted nothing the client's whole suite list; and an order that is not total. Two companies carry suites of the
/// same names and the same display keys, so only ids prove the scoping.
/// </para>
/// <para>
/// Not ported: <c>theExclusionLivesInThePredicate</c> asserts the Java repository's <c>findForSuites</c> query, which has no
/// HTTP shape; the inline-row exclusion it guards is asserted through the endpoint by
/// <see cref="Conditions_Should_LeaveOutAnInlineAttachment_When_ItHasNoTitleToServe"/>, and the query itself is B2's unit test.
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class SuiteEndpointTests : BothBackendsTest
{
    private Guid acme;
    private Guid umbra;
    private Guid acmeBanking;
    private Guid acmeMobile;
    private Guid acmeEmpty;
    private Guid umbraBanking;
    private Guid payments;
    private Guid refunds;
    private Guid partial;
    private Guid checkout;
    private Guid retired;
    private Guid mobilePayments;
    private Guid liveCondition;
    private Guid postAttachment;
    private Guid refundsAdded;
    private string lead = string.Empty;
    private string noGrant = string.Empty;
    private string admin = string.Empty;
    private string outsider = string.Empty;

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        umbra = await Seed.NamedCompanyAsync("Umbra", Cancellation);
        acmeBanking = await Seed.NamedProjectAsync(acme, "SAOLB", "Online Banking", Cancellation);
        acmeMobile = await Seed.NamedProjectAsync(acme, "SAMOB", "Mobile App", Cancellation);
        acmeEmpty = await Seed.NamedProjectAsync(acme, "SANEW", "Just Provisioned", Cancellation);
        umbraBanking = await Seed.NamedProjectAsync(umbra, "SUOLB", "Online Banking", Cancellation);

        var leadId = await Seed.ActiveMemberAsync(acme, "sx-lead", "L. Lead", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(acme, "sx-nogrant", "N. Grant", Cancellation);
        var adminId = await Seed.ActiveMemberAsync(acme, "sx-admin", "A. Admin", Cancellation);
        var outsiderId = await Seed.ActiveMemberAsync(umbra, "sx-outsider", "O. Engineer", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, acmeBanking, Cancellation);
        await Seed.CompanyGrantAsync(acme, RoleIds.CompanyAdmin, adminId, Cancellation);
        await Seed.ProjectGrantAsync(umbra, RoleIds.TestEngineer, outsiderId, umbraBanking, Cancellation);

        payments = await Seed.SuiteAsync(acme, acmeBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED", 5), Cancellation);
        refunds = await Seed.SuiteAsync(acme, acmeBanking, new SuiteRow("TS-2", 2, "Refunds", "APPROVED", 3), Cancellation);
        partial = await Seed.SuiteAsync(acme, acmeBanking, new SuiteRow("TS-3", 3, "Partial refunds", "IN_REVIEW", 1), Cancellation);
        checkout = await Seed.SuiteAsync(acme, acmeBanking, new SuiteRow("TS-4", 4, "Checkout", "DRAFT", 4), Cancellation);
        retired = await Seed.SuiteAsync(acme, acmeBanking, new SuiteRow("TS-5", 5, "Retired folder", "DEPRECATED", 9, Deleted: true), Cancellation);
        mobilePayments = await Seed.SuiteAsync(acme, acmeMobile, new SuiteRow("TS-6", 6, "Payments", "APPROVED"), Cancellation);
        var umbraPayments = await Seed.SuiteAsync(umbra, umbraBanking, new SuiteRow("TS-1", 1, "Payments", "APPROVED"), Cancellation);

        var refundCases = await Seed.SuiteCasesAsync(acme, acmeBanking, refunds, "acme-ref", 3, 0, Cancellation);
        var partialCases = await Seed.SuiteCasesAsync(acme, acmeBanking, partial, "acme-par", 2, 1, Cancellation);
        await Seed.SuiteCasesAsync(acme, acmeBanking, checkout, "acme-che", 0, 3, Cancellation);
        await Seed.SuiteCasesAsync(acme, acmeMobile, mobilePayments, "acme-mob", 4, 0, Cancellation);
        await Seed.SuiteCasesAsync(umbra, umbraBanking, umbraPayments, "umbra-pay", 5, 0, Cancellation);

        refundsAdded = refundCases[0];
        await Seed.CaseTagAsync(acme, refundCases[0], "smoke", Cancellation);
        await Seed.CaseTagAsync(acme, refundCases[1], "smoke", Cancellation);
        await Seed.SuiteAddedCaseAsync(acme, payments, refundCases[0], Cancellation);
        await Seed.SuiteTagRuleAsync(acme, payments, "smoke", Cancellation);
        await Seed.CaseTagAsync(acme, partialCases[2], "gone", Cancellation);
        await Seed.SuiteTagRuleAsync(acme, checkout, "gone", Cancellation);

        liveCondition = await Seed.LibraryConditionAsync(
            acme, acmeBanking, "Log in as standard user", "PRE", """["Open the application", "Enter valid credentials"]""", false, Cancellation);
        var retiredCondition = await Seed.LibraryConditionAsync(
            acme, acmeBanking, "Log in as the old admin", "PRE", """["Open the legacy console"]""", true, Cancellation);
        await Seed.SuiteConditionAsync(acme, refunds, "PRE", 0, liveCondition, null, Cancellation);
        await Seed.SuiteConditionAsync(acme, partial, "PRE", 0, retiredCondition, null, Cancellation);
        await Seed.SuiteConditionAsync(acme, checkout, "PRE", 0, null, """["Have a cart with two items"]""", Cancellation);
        postAttachment = await Seed.SuiteConditionAsync(acme, refunds, "POST", 0, liveCondition, null, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
        admin = await IssuedSessionAsync(adminId, acme);
        outsider = await IssuedSessionAsync(outsiderId, umbra);
    }

    [Test]
    public async Task Tree_Should_ListEveryLiveSuiteAndOnlyThose_When_TheProjectIsRead()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.That(suites.Select(suite => suite.Name), Is.EquivalentTo(new[] { "Payments", "Refunds", "Partial refunds", "Checkout" }));
    }

    [Test]
    public async Task Tree_Should_LeaveASoftDeletedSuiteOut_When_ItIsRead()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.That(suites.Select(suite => suite.Id), Does.Not.Contain(retired), "gone from the response, not marked in it");
    }

    [Test]
    public async Task Tree_Should_OrderByKeySequence_When_EveryPositionIsDifferentFromTheKeys()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var keys = suites.Select(suite => suite.Key).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(keys, Is.Ordered, "key_seq is a total order where position is sibling order and carries no meaning");
            Assert.That(keys, Is.Unique);
            Assert.That(keys, Is.EqualTo(new[] { "TS-1", "TS-2", "TS-3", "TS-4" }));
        });
    }

    [Test]
    public async Task Tree_Should_CarryNoParentAndNoPath_When_ASuiteIsServed()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).ItemNames(), Does.Not.Contain("parentId").And.Not.Contain("path"));
    }

    [Test]
    public async Task Tree_Should_AnswerAnEmptyListAnd200_When_TheProjectHasNoSuites()
    {
        var suites = await Api.Suites(admin).ListAsync(acmeEmpty, HttpStatusCode.OK, Cancellation);

        Assert.That(suites, Is.Empty, "a provisioned project holds no suite: no suites is not a missing project");
    }

    [Test]
    public async Task Tree_Should_ServeEveryRequiredField_When_ASuiteIsRead()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var suites = ApiClient.Deserialize<List<Suite>>(response);

        var refundsServed = suites.Single(suite => suite.Name == "Refunds");
        Assert.Multiple(() =>
        {
            Assert.That(
                new ServedJson(response.Content!).NamesOfItemKeyed("TS-2"),
                Is.SupersetOf(new[]
                {
                    "id", "key", "name", "caseCount", "filedCount", "addedCount", "taggedCount", "lifecycleStatus",
                    "preconditions", "postconditions", "lockVersion",
                }),
                "Suite's required fields per openapi.yaml");
            Assert.That(refundsServed.LifecycleStatus, Is.EqualTo(LifecycleStatus.APPROVED));
            Assert.That(refundsServed.Key, Is.EqualTo("TS-2"));
        });
    }

    [Test]
    public async Task Tree_Should_NeverExposeTheTenancyColumns_When_ASuiteIsServed()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        Assert.That(new ServedJson(response.Content!).ItemNames(), Does.Not.Contain("companyId").And.Not.Contain("projectId"));
    }

    [Test]
    public async Task CaseCount_Should_CountOnlyTheSuitesOwnMembers_When_AParentHoldsNothingFiled()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(suites.Single(suite => suite.Name == "Payments").CaseCount, Is.EqualTo(2), "one added, one tagged — a rollup would say 7");
            Assert.That(suites.Single(suite => suite.Name == "Refunds").CaseCount, Is.EqualTo(3));
            Assert.That(suites.Single(suite => suite.Name == "Partial refunds").CaseCount, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task CaseCount_Should_BeZeroAndNotNull_When_EveryCaseOfASuiteIsSoftDeleted()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var suites = ApiClient.Deserialize<List<Suite>>(response);

        Assert.That(suites.Single(suite => suite.Name == "Checkout").CaseCount, Is.Zero, "absent from a GROUP BY is 0 — the contract requires the field");
    }

    [Test]
    public async Task CaseCount_Should_NotCountAnotherProjectsCases_When_BothProjectsAreInOneCompany()
    {
        var suites = await Api.Suites(admin).ListAsync(acmeMobile, HttpStatusCode.OK, Cancellation);

        Assert.That(suites.Single(suite => suite.Name == "Payments").CaseCount, Is.EqualTo(4), "the sibling really is populated");
    }

    [Test]
    public async Task Membership_Should_CountFiledPlusAddedPlusTaggedDeduped_When_TheArmsOverlap()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(suites.Single(suite => suite.Name == "Payments").CaseCount, Is.EqualTo(2), "COUNT(*) over the union would say 3");
            Assert.That(suites.Single(suite => suite.Name == "Refunds").CaseCount, Is.EqualTo(3), "being claimed elsewhere does not unfile a case");
        });
    }

    [Test]
    public async Task Membership_Should_CountTheArmsSeparately_When_TheyOverlapAndSumToMoreThanTheCount()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var served = suites.Single(suite => suite.Name == "Payments");
        Assert.Multiple(() =>
        {
            Assert.That(served.FiledCount, Is.Zero, "nothing is filed in Payments");
            Assert.That(served.AddedCount, Is.EqualTo(served.CaseIds.Count).And.EqualTo(1));
            Assert.That(served.TaggedCount, Is.EqualTo(2));
            Assert.That(served.FiledCount + served.AddedCount + served.TaggedCount, Is.EqualTo(3).And.Not.EqualTo(served.CaseCount));
        });
    }

    [Test]
    public async Task Membership_Should_ReportTheFiledArmAlone_When_ASuiteHoldsOnlyFiledCases()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var served = suites.Single(suite => suite.Name == "Refunds");
        Assert.Multiple(() =>
        {
            Assert.That(served.FiledCount, Is.EqualTo(3));
            Assert.That(served.AddedCount, Is.Zero);
            Assert.That(served.TaggedCount, Is.Zero);
        });
    }

    [Test]
    public async Task Membership_Should_NotResurrectASoftDeletedCase_When_ARuleMatchesOnlyThat()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var served = suites.Single(suite => suite.Name == "Checkout");
        Assert.Multiple(() =>
        {
            Assert.That(served.TaggedCount, Is.Zero, "the tagged arm carries the union's own live-case predicate");
            Assert.That(served.CaseCount, Is.Zero);
        });
    }

    [Test]
    public async Task Membership_Should_ServeTheRulesAndTheAddedCasesAsLists_When_ASuiteIsRead()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var suites = ApiClient.Deserialize<List<Suite>>(response);

        var served = suites.Single(suite => suite.Name == "Payments");
        var bare = suites.Single(suite => suite.Name == "Refunds");
        Assert.Multiple(() =>
        {
            Assert.That(served.TagRules, Is.EqualTo(new[] { "smoke" }));
            Assert.That(served.CaseIds, Is.EqualTo(new[] { refundsAdded }));
            Assert.That(bare.TagRules, Is.Empty, "[] and never null: the contract requires both");
            Assert.That(bare.CaseIds, Is.Empty);
        });
    }

    [Test]
    public async Task Membership_Should_NotResolveASiblingProjectsCase_When_TheProjectPredicateIsTheOnlyBoundary()
    {
        var suites = await Api.Suites(admin).ListAsync(acmeMobile, HttpStatusCode.OK, Cancellation);

        Assert.That(suites.Single(suite => suite.Name == "Payments").CaseCount, Is.EqualTo(4));
    }

    [Test]
    public async Task Conditions_Should_ResolveAReferenceToTheLibraryEntry_When_ASuiteIsRead()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var preconditions = suites.Single(suite => suite.Name == "Refunds").Preconditions;
        Assert.Multiple(() =>
        {
            Assert.That(preconditions, Has.Count.EqualTo(1));
            Assert.That(preconditions[0].Title, Is.EqualTo("Log in as standard user"));
            Assert.That(preconditions[0].Body, Is.EqualTo(new[] { "Open the application", "Enter valid credentials" }), "an ordered list of actions");
            Assert.That(preconditions[0].ConditionId, Is.EqualTo(liveCondition));
        });
    }

    [Test]
    public async Task Conditions_Should_ExposeTheAttachmentsOwnId_When_TwoSuitesCouldReferenceOneEntry()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            suites.Single(suite => suite.Name == "Refunds").Preconditions[0].Id,
            Is.Not.EqualTo(liveCondition),
            "the id a list is keyed on is the attachment's, not the library condition's");
    }

    [Test]
    public async Task Conditions_Should_NotMarkASuitesOwnConditionInherited_When_ItIsRead()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var condition = suites.Single(suite => suite.Name == "Refunds").Preconditions[0];
        Assert.Multiple(() =>
        {
            Assert.That(condition.Inherited, Is.False);
            Assert.That(condition.InheritedFrom, Is.Null);
            Assert.That(condition.Inline, Is.False);
        });
    }

    [Test]
    public async Task Conditions_Should_LeaveOutAnInlineAttachment_When_ItHasNoTitleToServe()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.That(
            suites.Single(suite => suite.Name == "Checkout").Preconditions,
            Is.Empty,
            "a decision, not an oversight: the row has no column a title could come from");
    }

    [Test]
    public async Task Conditions_Should_DropAnAttachmentToARetiredEntry_When_ASuiteIsRead()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var served = suites.Single(suite => suite.Name == "Partial refunds");
        Assert.Multiple(() =>
        {
            Assert.That(served.Preconditions, Is.Empty);
            Assert.That(served.Postconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Conditions_Should_SeparateSetupFromCleanup_When_OneEntryIsAttachedAsBoth()
    {
        var suites = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        var served = suites.Single(suite => suite.Name == "Refunds");
        Assert.Multiple(() =>
        {
            Assert.That(served.Preconditions, Has.Count.EqualTo(1));
            Assert.That(served.Postconditions, Has.Count.EqualTo(1));
            Assert.That(served.Preconditions[0].Id, Is.Not.EqualTo(postAttachment));
            Assert.That(served.Postconditions[0].Id, Is.EqualTo(postAttachment));
            Assert.That(served.Postconditions[0].ConditionId, Is.EqualTo(liveCondition), "one procedure, two moments");
        });
    }

    [Test]
    public async Task Conditions_Should_ServeBothListsEmptyAndNeverNull_When_ASuiteHasNeither()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var suites = ApiClient.Deserialize<List<Suite>>(response);

        var served = suites.Single(suite => suite.Name == "Payments");
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(response.Content!).NamesOfItemKeyed("TS-1"), Does.Contain("preconditions").And.Contain("postconditions"));
            Assert.That(served.Preconditions, Is.Empty);
            Assert.That(served.Postconditions, Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_NotMixTheSuitesOfTwoProjects_When_TheirNamesCollide()
    {
        var banking = await Api.Suites(admin).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);
        var mobile = await Api.Suites(admin).ListAsync(acmeMobile, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(banking, Is.Not.Empty);
            Assert.That(banking.Select(suite => suite.Id), Does.Not.Contain(mobilePayments));
            Assert.That(mobile.Select(suite => suite.Name), Is.EqualTo(new[] { "Payments" }), "the sibling really is populated");
        });
    }

    [Test]
    public async Task Gates_Should_NotMixTheSuitesOfTwoCompanies_When_NamesAndKeysAreIdentical()
    {
        var theirs = await Api.Suites(outsider).ListAsync(umbraBanking, HttpStatusCode.OK, Cancellation);
        var ours = await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(theirs.Select(suite => suite.Name), Is.EqualTo(new[] { "Payments" }), "the fixture is hostile only if the other side collides");
            Assert.That(theirs.Select(suite => suite.Key), Is.EqualTo(new[] { "TS-1" }), "display keys are company-scoped");
            Assert.That(ours.Select(suite => suite.Id).Intersect(theirs.Select(suite => suite.Id)), Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_AnswerNotFound_When_AMemberWasGrantedNothing()
    {
        var response = await Api.Suites(noGrant).ListRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "company membership conveys no suite list");
    }

    [Test]
    public async Task Gates_Should_ReachTheProject_When_TheSameCallerIsGrantedIt()
    {
        var response = await Api.Suites(lead).ListRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the refusal above is the gate and not a broken route");
    }

    [Test]
    public async Task Gates_Should_AnswerUngrantedForeignAndMissingProjectsAlike_When_TheyAreAsked()
    {
        var ungranted = await Api.Suites(lead).ListRawAsync(acmeMobile, Cancellation);
        var foreign = await Api.Suites(lead).ListRawAsync(umbraBanking, Cancellation);
        var absent = await Api.Suites(lead).ListRawAsync(Ids.NewId(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(ungranted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreign.Content, Is.Empty, "a 404 that explains itself is still an oracle");
            Assert.That(absent.Content, Is.Empty);
        });
    }

    [Test]
    public async Task Gates_Should_ReachEveryProjectOfTheCompany_When_TheGrantIsCompanyScoped()
    {
        var banking = await Api.Suites(admin).ListRawAsync(acmeBanking, Cancellation);
        var mobile = await Api.Suites(admin).ListRawAsync(acmeMobile, Cancellation);
        var foreign = await Api.Suites(admin).ListRawAsync(umbraBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(banking.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(mobile.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "every project of the company the grant covers, and no other");
        });
    }

    [Test]
    public async Task Gates_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Suites(string.Empty).ListRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task Detail_Should_BeTheRowTheListServes_When_ASuiteIsAskedByItsId()
    {
        var listed = (await Api.Suites(lead).ListAsync(acmeBanking, HttpStatusCode.OK, Cancellation)).Single(suite => suite.Id == refunds);

        var detail = await Api.Suites(lead).GetAsync(acmeBanking, refunds, HttpStatusCode.OK, Cancellation);

        Assert.That(
            JsonSerializer.Serialize(detail, TcmsJson.Options),
            Is.EqualTo(JsonSerializer.Serialize(listed, TcmsJson.Options)),
            "a second definition of a suite's wire shape is the defect the shared renderer prevents");
    }

    [Test]
    public async Task Detail_Should_AnswerNotFound_When_TheSuiteIsInASiblingProjectTheCallerCanSee()
    {
        var through = await Api.Suites(admin).GetRawAsync(acmeBanking, mobilePayments, Cancellation);
        var own = await Api.Suites(admin).GetRawAsync(acmeMobile, mobilePayments, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(through.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(own.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the row is reachable through its own project");
        });
    }

    [Test]
    public async Task Detail_Should_AnswerNotFound_When_AMemberWasGrantedNothing()
    {
        var response = await Api.Suites(noGrant).GetRawAsync(acmeBanking, refunds, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Detail_Should_AnswerMissingForeignAndDeletedSuitesAlike_When_TheyAreAsked()
    {
        var missing = await Api.Suites(lead).GetRawAsync(acmeBanking, Ids.NewId(), Cancellation);
        var deleted = await Api.Suites(lead).GetRawAsync(acmeBanking, retired, Cancellation);
        var foreign = await Api.Suites(lead).GetRawAsync(umbraBanking, refunds, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(missing.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(foreign.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(missing.Content, Is.Empty, "a 404 that explains itself is still an oracle");
        });
    }

    [Test]
    public async Task Detail_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Suites(string.Empty).GetRawAsync(acmeBanking, refunds, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }
}
