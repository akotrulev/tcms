using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// Isolation — a review id is resolved through its project, never the company — and the settings endpoint that holds
/// §6g's policy.
/// </summary>
public sealed partial class ReviewEndpointTests
{
    [Test]
    [Category(Awaits028)]
    public async Task Isolation_Should_Answer404AndWriteNothing_When_TheReviewIsASiblingProjects()
    {
        var review = await Banking.OpenPlanReviewAsync(lead);

        var response = await Api.Reviews(lead).ParticipateRawAsync(acmeMobile, review, new ReviewVerdictDto { Verdict = "LGTM" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "RLS scopes a lookup to the company; the project is the endpoint's job");
        Assert.That(await ReviewRows.ParticipationCountAsync(acme, review, Cancellation), Is.Zero);
    }

    [Test]
    [Category(Awaits028)]
    public async Task Isolation_Should_Answer404NotAnEmptyList_When_AnotherCompanysCallerReads()
    {
        var plan = await Banking.PlanAsync(lead, "Release 5.4");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var response = await Api.Reviews(outsider).ListRawAsync(acmeBanking, "PLAN", plan, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    [Category(Awaits028)]
    public async Task Isolation_Should_Answer404_When_TheMemberHoldsNoGrant()
    {
        var plan = await Banking.PlanAsync(lead, "Release 5.5");
        await Banking.MovePlanAsync(lead, plan, PlanStatusInputStatus.IN_REVIEW);

        var response = await Api.Reviews(noGrant).ListRawAsync(acmeBanking, "PLAN", plan, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "an unreachable project and a missing one are one answer (§6t)");
    }

    [Test]
    public async Task Isolation_Should_RefuseSubjectType_When_ItIsNotAReviewSubject()
    {
        var response = await Api.Reviews(lead).ListRawAsync(acmeBanking, "RUN", Ids.NewId(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"a field error, not an empty list: {response.Content}");
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("subjectType"));
    }

    [Test]
    public async Task Isolation_Should_AnswerAnEmptyArray_When_NobodyEverSubmittedTheSubject()
    {
        var reviews = await Api.Reviews(lead).ListAsync(acmeBanking, ReviewSubjectType.CASE, caseOne, Cancellation);

        Assert.That(reviews, Is.Empty, "the ordinary answer for an artifact nobody submitted");
    }

    [Test]
    public async Task Settings_Should_AnswerTheDefaults_When_TheProjectCarriesNoDeliberateConfiguration()
    {
        await Api.Projects(lead).UpdateSettingsAsync(acmeMobile, new ReviewSettingsDto(), HttpStatusCode.OK, Cancellation);

        var settings = await Api.Projects(lead).SettingsAsync(acmeMobile, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.ReviewEnabledCase, Is.False);
            Assert.That(settings.ReviewEnabledSuite, Is.False);
            Assert.That(settings.ReviewEnabledPlan, Is.False);
            Assert.That(settings.RequiredPeerReviews, Is.Zero);
            Assert.That(settings.AuthorMayApproveOwnWork, Is.False, "the rule is ON by default, which is this field being false");
            Assert.That(settings.EditAfterApproval, Is.EqualTo(EditAfterApproval.RETAIN));
        });
    }

    [Test]
    public async Task Settings_Should_LetAViewerRead_When_TheViewerHoldsProjectReadOnly()
    {
        var response = await Api.Projects(viewer).SettingsRawAsync(acmeBanking, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"§6g's 'no extra UI' needs every reader to know: {response.Content}");
    }

    [Test]
    public async Task Settings_Should_Refuse403WithoutNamingTheKeyInTheDetail_When_AnEngineerWrites()
    {
        var response = await Api.Projects(engineer).UpdateSettingsRawAsync(acmeBanking, new ReviewSettingsDto(), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.That(ApiClient.Deserialize<Problem>(response).Detail, Does.Not.Contain("project:settings"));
    }

    [Test]
    public async Task Settings_Should_Answer404OnBothVerbs_When_TheCallerHoldsNoGrant()
    {
        var read = await Api.Projects(noGrant).SettingsRawAsync(acmeBanking, Cancellation);
        var write = await Api.Projects(noGrant).UpdateSettingsRawAsync(acmeBanking, new ReviewSettingsDto(), Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project is not confirmed");
            Assert.That(write.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [TestCase(21)]
    [TestCase(-1)]
    public async Task Settings_Should_RefuseRequiredPeerReviews_When_ItIsOutsideTheBounds(int requiredPeerReviews)
    {
        var response = await Api.Projects(lead).UpdateSettingsRawAsync(
            acmeBanking, new ReviewSettingsDto { RequiredPeerReviews = requiredPeerReviews }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("requiredPeerReviews"));
    }

    [Test]
    public async Task Settings_Should_RefuseEditAfterApproval_When_TheModeIsUnknown()
    {
        var response = await Api.Projects(lead).UpdateSettingsRawAsync(
            acmeBanking, new ReviewSettingsDto { EditAfterApproval = "REREVIEW" }, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), $"a field error, not a 500: {response.Content}");
        Assert.That(ApiClient.ErrorFields(response), Does.Contain("editAfterApproval"));
    }

    [Test]
    public async Task Settings_Should_RoundTripAndNameTheEditor_When_AValueIsSaved()
    {
        await Api.Projects(lead).UpdateSettingsAsync(
            acmeBanking,
            new ReviewSettingsDto { ReviewEnabledPlan = true, RequiredPeerReviews = 2, EditAfterApproval = "RE_REVIEW" },
            HttpStatusCode.OK,
            Cancellation);

        var settings = await Api.Projects(lead).SettingsAsync(acmeBanking, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(settings.ReviewEnabledPlan, Is.True);
            Assert.That(settings.ReviewEnabledCase, Is.False);
            Assert.That(settings.RequiredPeerReviews, Is.EqualTo(2));
            Assert.That(settings.EditAfterApproval, Is.EqualTo(EditAfterApproval.RE_REVIEW));
            Assert.That(settings.UpdatedBy?.Id, Is.EqualTo(leadId));
            Assert.That(settings.UpdatedAt, Is.Not.Null);
        });
    }
}
