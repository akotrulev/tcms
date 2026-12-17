using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Project;

/// <summary>
/// <c>GET /projects/{id}/settings/review-impact</c> — what a change to the review settings would land on: the review-owned
/// counts (open reviews per subject type, reviews awaiting final approval), the counts the leaf modules contribute
/// through <c>IReviewImpactSource</c> (draft documentation pages, plans blocked from running), the gate on the settings
/// write key, and <c>reviewEnabledDoc</c> on the settings wire. Ported from
/// <c>backend/src/test/java/com/tcms/project/ReviewImpactEndpointTest.java</c>; its nested groups (TheCounts, TheSpi,
/// TheGate, ReviewEnabledDoc) are the name prefixes here.
/// </summary>
/// <remarks>
/// <para>
/// The review rows are written past the API (<see cref="Seed.OpenReviewAsync"/>): the question is what the counts say
/// about rows in a given state, not how the rows got there. A review's subject id has no foreign key, so no case, suite,
/// plan or page stands behind them, and these counts reach no module a later plan ports. Each test has its own Acme with
/// Impact and its sibling; a Test Lead, Test Engineer and Viewer on Impact and a member with no grant.
/// </para>
/// <para>
/// The Java <c>TheSpi.defaultsAnswerNone</c> instantiated the interface with its default methods; its observable — a
/// project nothing contributes to answers <c>0</c> and <c>[]</c>, never <c>null</c> — is the all-zeros test.
/// <c>TheSpi.registeredSourcesAreFolded</c> summed the live beans; here a draft page is seeded and the fold must count it,
/// which needs documentation's source (<c>Awaits-029</c>).
/// </para>
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed class ReviewImpactEndpointTests : BothBackendsTest
{
    private Guid acme;
    private Guid impact;
    private Guid sibling;
    private Guid leadId;
    private Guid engineerId;
    private Guid viewerId;
    private string lead = string.Empty;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    [SetUp]
    public async Task SeedTheProject()
    {
        acme = await Seed.NamedCompanyAsync("Acme", Cancellation);
        impact = await Seed.NamedProjectAsync(acme, "RIA", "Impact", Cancellation);
        sibling = await Seed.NamedProjectAsync(acme, "RIB", "Sibling", Cancellation);
        await Seed.CompanyDefaultsAsync(acme, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, impact, Cancellation);
        await Seed.ProjectDefaultsAsync(acme, sibling, Cancellation);

        leadId = await Seed.ActiveMemberAsync(acme, "ri-lead", "L. Lead", Cancellation);
        engineerId = await Seed.ActiveMemberAsync(acme, "ri-engineer", "E. Engineer", Cancellation);
        viewerId = await Seed.ActiveMemberAsync(acme, "ri-viewer", "V. Viewer", Cancellation);
        var noGrantId = await Seed.ActiveMemberAsync(acme, "ri-nogrant", "N. Grant", Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestLead, leadId, impact, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.TestEngineer, engineerId, impact, Cancellation);
        await Seed.ProjectGrantAsync(acme, RoleIds.Viewer, viewerId, impact, Cancellation);

        lead = await IssuedSessionAsync(leadId, acme);
        engineer = await IssuedSessionAsync(engineerId, acme);
        viewer = await IssuedSessionAsync(viewerId, acme);
        noGrant = await IssuedSessionAsync(noGrantId, acme);
    }

    [Test]
    public async Task Counts_Should_AnswerZerosAndAnEmptyListNeverANull_When_TheProjectIsUntouched()
    {
        var response = await Api.Projects(lead).ReviewImpactRawAsync(impact, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), response.Content);
        var counts = ApiClient.Deserialize<ReviewImpact>(response);
        Assert.Multiple(() =>
        {
            Assert.That(counts.CasesInReview, Is.Zero);
            Assert.That(counts.SuitesInReview, Is.Zero);
            Assert.That(counts.PlansInReview, Is.Zero);
            Assert.That(counts.DocsInReview, Is.Zero);
            Assert.That(counts.AwaitingFinalApproval, Is.Zero);
            Assert.That(counts.DraftDocPages, Is.Zero, "a source that answers nothing contributes 0");
            Assert.That(counts.PlansBlockedFromRunning, Is.Not.Null.And.Empty, "and []");
            Assert.That(new ServedJson(response.Content!).NullNames(), Is.Empty, "the contract says nothing here is null");
        });
    }

    [Test]
    public async Task Counts_Should_CountOpenReviewsPerSubjectTypeAndSkipClosedOnes_When_EveryTypeIsInReview()
    {
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.SUITE, engineerId, Cancellation);
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.PLAN, engineerId, Cancellation);
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.DOC, engineerId, Cancellation);
        var closed = await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        await Seed.WithdrawReviewAsync(acme, closed, Cancellation);

        var counts = await Api.Projects(lead).ReviewImpactAsync(impact, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(counts.CasesInReview, Is.EqualTo(2), "the withdrawn third is not in review");
            Assert.That(counts.SuitesInReview, Is.EqualTo(1));
            Assert.That(counts.PlansInReview, Is.EqualTo(1));
            Assert.That(counts.DocsInReview, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Counts_Should_CountAReviewAwaitingFinalApprovalOnce_When_PeersOtherThanTheSubmitterSaidLgtm()
    {
        var peerApproved = await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        var selfApproved = await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        var changesRequested = await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        await Seed.OpenReviewAsync(acme, impact, ReviewSubjectType.CASE, engineerId, Cancellation);
        await Seed.PeerVerdictAsync(acme, peerApproved, leadId, ReviewVerdict.LGTM, Cancellation);
        await Seed.PeerVerdictAsync(acme, peerApproved, viewerId, ReviewVerdict.LGTM, Cancellation);
        await Seed.PeerVerdictAsync(acme, selfApproved, engineerId, ReviewVerdict.LGTM, Cancellation);
        await Seed.PeerVerdictAsync(acme, changesRequested, leadId, ReviewVerdict.CHANGES_REQUESTED, Cancellation);

        var counts = await Api.Projects(lead).ReviewImpactAsync(impact, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(counts.CasesInReview, Is.EqualTo(4));
            Assert.That(
                counts.AwaitingFinalApproval,
                Is.EqualTo(1),
                "one review however many peers said LGTM; the submitter's own LGTM and a CHANGES_REQUESTED do not count");
        });
    }

    [Test]
    public async Task Counts_Should_LeaveOutAnotherProjectsReviews_When_TheSiblingHasOne()
    {
        await Seed.OpenReviewAsync(acme, sibling, ReviewSubjectType.CASE, engineerId, Cancellation);

        var counts = await Api.Projects(lead).ReviewImpactAsync(impact, Cancellation);

        Assert.That(counts.CasesInReview, Is.Zero);
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Sources_Should_FoldTheDraftPagesIn_When_TheProjectHasADraftDocumentationPage()
    {
        await Seed.DraftDocPageAsync(acme, impact, $"DOC-{Ids.NewId():N}", Cancellation);

        var counts = await Api.Projects(lead).ReviewImpactAsync(impact, Cancellation);

        Assert.That(counts.DraftDocPages, Is.EqualTo(1), "a module joins the counts by registering a source");
    }

    [Test]
    public async Task Gate_Should_Refuse403NamingTheKey_When_AViewerAsks()
    {
        var response = await Api.Projects(viewer).ReviewImpactRawAsync(impact, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"the counts describe the team's backlog: {response.Content}");
        var problem = ApiClient.Deserialize<Problem>(response);
        Assert.Multiple(() =>
        {
            Assert.That(problem.Permission, Is.EqualTo("project:settings"));
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.PROJECT));
        });
    }

    [Test]
    public async Task Gate_Should_Refuse403_When_ATestEngineerAsks()
    {
        var response = await Api.Projects(engineer).ReviewImpactRawAsync(impact, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), $"gated on the settings WRITE key, not project:read: {response.Content}");
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheCallerHoldsNoGrant()
    {
        var response = await Api.Projects(noGrant).ReviewImpactRawAsync(impact, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "§6t");
    }

    [Test]
    public async Task Gate_Should_AnswerUnauthorized_When_TheCallerIsAnonymous()
    {
        var response = await Api.Projects(string.Empty).ReviewImpactRawAsync(impact, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task DocOptIn_Should_DefaultToFalseAndRoundTrip_When_PutThroughTheSettings()
    {
        var before = await Api.Projects(lead).SettingsAsync(impact, Cancellation);

        var written = await Api.Projects(lead).UpdateSettingsAsync(
            impact, new ReviewSettingsDto { ReviewEnabledDoc = true, RequiredPeerReviews = 1 }, HttpStatusCode.OK, Cancellation);

        var after = await Api.Projects(lead).SettingsAsync(impact, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(before.ReviewEnabledDoc, Is.False);
            Assert.That(written.ReviewEnabledDoc, Is.True);
            Assert.That(after.ReviewEnabledDoc, Is.True);
        });
    }
}
