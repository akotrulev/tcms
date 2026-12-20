using System.Globalization;
using System.Net;
using RestSharp;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>GET /projects/{id}/reviews</c> and the four writes on a review — a peer verdict, a comment and its resolution, a
/// reviewer asked and withdrawn — over HTTP, with the review rows the three status ladders write behind them, against
/// real Postgres with RLS in force. What it exists to catch: a withdrawal recorded as a rejection; <c>APPROVED</c>
/// accepted as a peer verdict (a second door to the sign-off); a gate everybody passes (~~the Viewer~~ a CI reader holds
/// <c>case:comment</c> and not <c>plan:review</c>); a review record for two of the three artifacts; a version pinned
/// late; two open reviews for one subject. Then the project's own §6g policy: the opt-in, author-cannot-approve, the
/// peer minimum pinned at submission and the edit-after-approval mode. Ported from
/// <c>backend/src/test/java/com/tcms/project/ReviewEndpointTest.java</c>; its nested groups are the name prefixes here,
/// one partial file each.
/// </summary>
/// <remarks>
/// <para>
/// Each test has its own Acme (Online Banking, Mobile App) and Umbra (Online Banking), the seed functions' defaults, and
/// review turned on for every subject type of all three projects with no peer minimum and the author allowed to approve:
/// the record is what most tests assert, and most have one persona submit and approve. Personas: a Manager on both
/// Acme projects (membership name "L. Lead of Acme"), two Members (the engineer and a colleague) and a reader holding Automation Service on Banking, a member with no grant,
/// and Umbra's Manager. Banking holds the suite <c>TS-1</c> Payments with the DRAFT cases <c>TC-1</c> and
/// <c>TC-2</c>; Acme and Umbra each hold a team called QA.
/// </para>
/// <para>
/// A review opens only through its subject's ladder, which belongs to a later plan (plan 026 §2, D3): until that
/// ladder was due, its tests carried the plan's awaiting category. Plan 027's Q1 removed the suite and case ones and
/// plan 028's Q1 the plan ones, which are red on <c>501</c> until the plan create and status moves are ported. Plans
/// are created through <c>POST /plans</c>, as the Java created them, so their shape is never a fixture's opinion.
/// </para>
/// </remarks>
[TestFixture]
public sealed partial class ReviewEndpointTests : ApiTest
{
    private Guid acme;
    private Guid umbra;
    private Guid acmeBanking;
    private Guid acmeMobile;
    private Guid leadId;
    private Guid engineerId;
    private Guid colleagueId;
    private Guid readerId;
    private Guid noGrantId;
    private Guid outsiderId;
    private Guid acmeQaTeam;
    private Guid umbraTeam;
    private Guid payments;
    private Guid caseOne;
    private Guid caseTwo;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string colleague = string.Empty;
    private string reader = string.Empty;
    private string noGrant = string.Empty;
    private string outsider = string.Empty;

    private ReviewFlow Banking => new(Api, acmeBanking, Ids, Cancellation);

    [SetUp]
    public async Task SeedTheTwoCompanies()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        umbra = await Seed.NamedCompanyAsync("Umbra", Cancellation);
        acmeBanking = await Seed.NamedProjectAsync(acme, "RVAOLB", "Online Banking", Cancellation);
        acmeMobile = await Seed.NamedProjectAsync(acme, "RVAMOB", "Mobile App", Cancellation);
        var umbraBanking = await Seed.NamedProjectAsync(umbra, "RVUOLB", "Online Banking", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.CompanyDefaultsAsync(umbra, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, acmeBanking, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, acmeMobile, Cancellation);
        await Seed.ProjectDefaultsAsync(umbra, umbraBanking, Cancellation);

        leadId = await Seed.ActiveMemberAsync(acme, "rv-lead", "L. Lead of Acme", Cancellation);
        engineerId = await Seed.ActiveMemberAsync(acme, "rv-engineer", "E. Engineer", Cancellation);
        colleagueId = await Seed.ActiveMemberAsync(acme, "rv-colleague", "C. Colleague", Cancellation);
        readerId = await Seed.ActiveMemberAsync(acme, "rv-reader", "R. Reader", Cancellation);
        noGrantId = await Seed.ActiveMemberAsync(acme, "rv-nogrant", "N. Grant", Cancellation);
        outsiderId = await Seed.ActiveMemberAsync(umbra, "rv-outsider", "O. Outsider", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, leadId, acmeBanking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Manager, leadId, acmeMobile, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, engineerId, acmeBanking, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Member, colleagueId, acmeBanking, Cancellation); // 034: was Viewer. A Member comments and is asked like anyone on the project.
        await Seed.ProjectGrantAsync(acme, RoleIds.AutomationService, readerId, acmeBanking, Cancellation); // 034: was Viewer. Automation Service: the only project grant left that reads without contributing.
        await Seed.ProjectGrantAsync(umbra, RoleIds.Manager, outsiderId, umbraBanking, Cancellation);
        acmeQaTeam = await Seed.TeamAsync(acme, "QA", Cancellation);
        umbraTeam = await Seed.TeamAsync(umbra, "QA", Cancellation);

        payments = await Seed.KeyedSuiteAsync(acme, acmeBanking, "TS-1", 1, "Payments", Cancellation);
        caseOne = await Seed.KeyedCaseAsync(acme, acmeBanking, payments, "TC-1", 1, "Card payment succeeds", Cancellation);
        caseTwo = await Seed.KeyedCaseAsync(acme, acmeBanking, payments, "TC-2", 2, "Refund is issued", Cancellation);

        await Seed.ReviewSettingsAsync(acme, acmeBanking, 0, true, Cancellation);
        await Seed.ReviewSettingsAsync(acme, acmeMobile, 0, true, Cancellation);
        await Seed.ReviewSettingsAsync(umbra, umbraBanking, 0, true, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        engineer = await IssuedSessionAsync(engineerId, acme);
        colleague = await IssuedSessionAsync(colleagueId, acme);
        reader = await IssuedSessionAsync(readerId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
        outsider = await IssuedSessionAsync(outsiderId, umbra);
    }

    [Test]
    public async Task Ladders_Should_OpenAReviewPinnedToTheSubmittedVersion_When_APlanIsSubmitted()
    {
        var plan = await Banking.PlanAsync(lead, "Release 4.3");

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(ReviewState.IN_REVIEW));
            Assert.That(review.SubjectVersionNo, Is.EqualTo(1), "the plan's current version, pinned at submission");
            Assert.That(review.SubmittedBy?.DisplayName, Is.EqualTo("L. Lead of Acme"), "the membership's name, never the account's (§6u)");
            Assert.That(review.Participations, Is.Empty);
            Assert.That(review.ApprovedBy, Is.Null);
        });
    }

    [Test]
    public async Task Ladders_Should_CloseItNameTheSignerAndWriteTheApproval_When_ThePlanIsApproved()
    {
        var plan = await Banking.PlanAsync(lead, "Release 4.4");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.APPROVED);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(ReviewState.APPROVED));
            Assert.That(review.ApprovedBy?.Id, Is.EqualTo(leadId));
            Assert.That(review.ApprovedAt, Is.Not.Null);
            Assert.That(review.Participations.Select(row => row.Kind), Is.EqualTo(new[] { ReviewParticipationKind.APPROVAL }));
            Assert.That(review.Participations.Select(row => row.Verdict), Is.EqualTo(new[] { ReviewVerdict.APPROVED }));
        });
    }

    [Test]
    public async Task Ladders_Should_RecordAWithdrawalWithNoVerdict_When_TheSubmitterTakesItBack()
    {
        var plan = await Banking.PlanAsync(engineer, "Release 4.5");
        await Banking.MovePlanAsync(engineer, plan, PlanStatusInputStatus.IN_REVIEW);

        await Banking.MovePlanAsync(engineer, plan, PlanStatusInputStatus.DRAFT);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(ReviewState.WITHDRAWN), "nobody judged this plan — its author stopped asking");
            Assert.That(review.Participations, Is.Empty, "a withdrawal is not a verdict and must not read as one");
        });
    }

    [Test]
    public async Task Ladders_Should_RecordARejectionWithItsVerdict_When_SomebodyElseSendsItBack()
    {
        var plan = await Banking.PlanAsync(engineer, "Release 4.6");
        await Banking.MovePlanAsync(engineer, plan, PlanStatusInputStatus.IN_REVIEW);

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.DRAFT);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        Assert.Multiple(() =>
        {
            Assert.That(review.State, Is.EqualTo(ReviewState.REJECTED));
            Assert.That(review.Participations.Select(row => row.Kind), Is.EqualTo(new[] { ReviewParticipationKind.APPROVAL }));
            Assert.That(review.Participations.Select(row => row.Verdict), Is.EqualTo(new[] { ReviewVerdict.REJECTED }));
            Assert.That(review.Participations.Select(row => row.User?.Id), Is.EqualTo(new Guid?[] { leadId }));
        });
    }

    [Test]
    public async Task Ladders_Should_WriteNothing_When_AMoveNeverTouchesReview()
    {
        var plan = await Banking.PlanAsync(lead, "Release 4.7");

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.DRAFT);

        Assert.That(await Banking.ReviewsOfAsync(lead, ReviewSubjectType.PLAN, plan), Is.Empty, "a team that never reviews accumulates no reviews");
    }

    [Test]
    public async Task Ladders_Should_OpenASecondReviewWithOnlyOneOpen_When_ThePlanIsResubmitted()
    {
        var plan = await Banking.PlanAsync(lead, "Release 4.8");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.DRAFT);

        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var reviews = await Banking.ReviewsOfAsync(lead, ReviewSubjectType.PLAN, plan);
        var open = await ReviewRows.OpenReviewCountAsync(acme, ReviewSubjectType.PLAN, plan, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(reviews, Has.Count.EqualTo(2));
            Assert.That(reviews[0].State, Is.EqualTo(ReviewState.IN_REVIEW), "newest first — the open one leads");
            Assert.That(open, Is.EqualTo(1), "the partial unique index has one row to adjudicate, not two");
        });
    }

    [Test]
    public async Task Ladders_Should_WriteTheSameRecord_When_ASuiteIsSubmittedOnItsOwnLadder()
    {
        await Banking.MoveSuiteAsync(engineer, payments, LifecycleStatus.IN_REVIEW);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.SUITE, payments);
        Assert.Multiple(() =>
        {
            Assert.That(review.SubjectType, Is.EqualTo(ReviewSubjectType.SUITE));
            Assert.That(review.State, Is.EqualTo(ReviewState.IN_REVIEW));
            Assert.That(review.SubmittedBy?.Id, Is.EqualTo(engineerId));
        });
    }

    [Test]
    public async Task Ladders_Should_OpenOneReviewPerCaseAndCloseExactlyThose_When_CasesMoveInBulk()
    {
        await Banking.MoveCasesAsync(engineer, LifecycleStatus.IN_REVIEW, caseOne, caseTwo);
        var submittedOne = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.CASE, caseOne);
        var submittedTwo = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.CASE, caseTwo);

        await Banking.MoveCasesAsync(lead, LifecycleStatus.APPROVED, caseOne, caseTwo);

        var approvedOne = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.CASE, caseOne);
        var approvedTwo = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.CASE, caseTwo);
        Assert.Multiple(() =>
        {
            Assert.That(submittedOne.State, Is.EqualTo(ReviewState.IN_REVIEW), "§6g's common case — a case");
            Assert.That(submittedTwo.State, Is.EqualTo(ReviewState.IN_REVIEW));
            Assert.That(approvedOne.State, Is.EqualTo(ReviewState.APPROVED));
            Assert.That(approvedTwo.ApprovedBy?.Id, Is.EqualTo(leadId));
        });
    }

    [Test]
    public async Task Ladders_Should_KeepTheSubmittedVersion_When_ThePlanIsEditedInReview()
    {
        var plan = await Banking.PlanAsync(lead, "Release 4.9");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);
        var submittedAt = (await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan)).SubjectVersionNo;

        await Banking.AddSuiteToPlanAsync(lead, plan, payments);

        var review = await Banking.OnlyReviewAsync(lead, ReviewSubjectType.PLAN, plan);
        var planVersion = await ReviewRows.PlanVersionAsync(acme, plan, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(review.SubjectVersionNo, Is.EqualTo(submittedAt), $"the reviewer was asked to read v{submittedAt}");
            Assert.That(planVersion, Is.GreaterThan(submittedAt), "the fixture means something only if the plan moved on");
        });
    }

    [TestCase(Method.Get, "/api/v1/projects/{0}/reviews?subjectType=CASE&subjectId={1}")]
    [TestCase(Method.Post, "/api/v1/projects/{0}/reviews/{1}/participations")]
    [TestCase(Method.Post, "/api/v1/projects/{0}/reviews/{1}/assignees")]
    [TestCase(Method.Delete, "/api/v1/projects/{0}/reviews/{1}/assignees/{2}")]
    [TestCase(Method.Post, "/api/v1/projects/{0}/reviews/{1}/comments")]
    [TestCase(Method.Put, "/api/v1/projects/{0}/reviews/{1}/comments/{2}/resolution")]
    public async Task Anonymous_Should_AnswerUnauthorized_When_AReviewOperationIsAsked(Method method, string pathTemplate)
    {
        var path = string.Format(CultureInfo.InvariantCulture, pathTemplate, acmeBanking, Ids.NewId(), Ids.NewId());

        var response = await Api.Operations(string.Empty).SendRawAsync(method, path, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), $"{method} {pathTemplate}");
    }
}
