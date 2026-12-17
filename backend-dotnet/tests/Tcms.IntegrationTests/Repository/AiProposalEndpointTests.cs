using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// <c>/projects/{projectId}/ai-proposals</c> — filing a generated case, and who is allowed to say it was checked. Ported from
/// <c>backend/src/test/java/com/tcms/repository/AiProposalEndpointTest.java</c>, one .NET group of tests per Java nested class: <c>Gate_</c>, <c>Verdict_</c>, <c>Body_</c>,
/// <c>Replay_</c> (the Java <c>Idempotency</c>) here, <c>Queue_</c> and <c>Decision_</c> and <c>Verifies_</c> in their own files.
/// </summary>
/// <remarks>
/// A proposal is stored unvalidated: <see cref="ProposalBodies.Minimal"/> is filed and refused at accept, <see cref="ProposalBodies.Full"/> is also a legal case, so the two
/// differ in exactly the field under test, and a proposal reads back as <see cref="AiProposalDto"/>, whose case is the fragment as filed.
/// The eight tests that build a page through <c>POST /doc-pages</c>, read its links back or wait for <c>repository.proposal_accepted</c> to reach its consumer carry
/// <c>[Category("Awaits-029")]</c> (plan 027 §2): the documentation module is plan 029's, and its first <c>Q</c> task removes the category. Everything else in the class
/// belongs to this plan. Each test seeds two fresh companies, so a case or proposal it counts is its own; the Java reset the tables between tests. Not in the Java class: the
/// anonymous-401 test for the five operations.
/// </remarks>
[TestFixture]
[Category("BothBackends")]
public sealed partial class AiProposalEndpointTests : BothBackendsTest
{
    private CaseLifecycleWorld crew = null!;
    private string engineer = string.Empty;
    private string viewer = string.Empty;
    private string noGrant = string.Empty;

    [SetUp]
    public async Task SeedThePeople()
    {
        crew = await new AiProposalSeeder(Seed).SeedAsync(Cancellation);
        engineer = await IssuedSessionAsync(crew.Engineer, crew.Acme);
        viewer = await IssuedSessionAsync(crew.Viewer, crew.Acme);
        noGrant = await IssuedSessionAsync(crew.NoGrant, crew.Acme);
    }

    [Test]
    public async Task Gate_Should_Answer201WithALocation_When_AnEngineerFilesAProposal()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund a payment"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        var filed = ApiClient.Deserialize<AiProposalDto>(response);
        Assert.Multiple(() =>
        {
            Assert.That(filed.Status, Is.EqualTo("PENDING"));
            Assert.That(filed.Title, Is.EqualTo("Refund a payment"));
            Assert.That(ApiClient.Header(response, "Location"), Is.EqualTo($"/api/v1/projects/{crew.Banking}/ai-proposals/{filed.Id}"));
        });
    }

    [Test]
    public async Task Gate_Should_Answer403AndFileNothing_When_AViewerFiles()
    {
        var response = await Api.AiProposals(viewer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund a payment"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), "proposing is creating, not reading: a gate like its neighbours' lets the read-only stakeholder fill the reviewer's queue");
        Assert.That(await CaseWrites.RowCountAsync(crew.Acme, "ai_proposal", Cancellation), Is.Zero);
    }

    [Test]
    public async Task Gate_Should_NamePermissionAndNoPermissionKey_When_AFilingIsForbidden()
    {
        var response = await Api.AiProposals(viewer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(response), Does.Not.Contain("case:create"), "a key is not actionable by someone who cannot grant it to themselves");
            Assert.That(ApiClient.Body(response), Does.Contain("permission"));
        });
    }

    [Test]
    public async Task Gate_Should_AnswerTheQueue200_When_AViewerReads()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund a payment"), null, HttpStatusCode.Created, Cancellation);

        var response = await Api.AiProposals(viewer).ListRawAsync(crew.Banking, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a proposal is a proposed case, and a viewer may read cases");
    }

    [Test]
    public async Task Gate_Should_Answer404NeverForbidden_When_TheMemberHoldsNoGrant()
    {
        var filed = await Api.AiProposals(noGrant).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, Cancellation);
        var listed = await Api.AiProposals(noGrant).ListRawAsync(crew.Banking, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(listed.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        });
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheProjectIsAnotherClients()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.UmbraBanking, ProposalBodies.Minimal("Refund"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "not a 403");
    }

    [Test]
    public async Task Gate_Should_Answer404_When_TheProposalIsReadThroughASiblingProjectsPath()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, HttpStatusCode.Created, Cancellation);

        var response = await Api.AiProposals(engineer).GetRawAsync(crew.Locked, filed.Id, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "the project gate answers first; even past it the row is not in the other project");
    }

    [Test]
    public async Task Gate_Should_Answer401OnEveryOperation_When_NoTokenIsSent()
    {
        var anonymous = Api.AiProposals(string.Empty);
        var proposal = Ids.NewId();

        var file = await anonymous.FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, Cancellation);
        var list = await anonymous.ListRawAsync(crew.Banking, null, Cancellation);
        var read = await anonymous.GetRawAsync(crew.Banking, proposal, Cancellation);
        var accept = await anonymous.AcceptRawAsync(crew.Banking, proposal, Cancellation);
        var reject = await anonymous.RejectRawAsync(crew.Banking, proposal, null, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(file.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(list.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(accept.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(reject.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        });
    }

    [Test]
    public async Task Verdict_Should_LandUnverifiedFromNobody_When_NoVerdictIsClaimed()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund a payment"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.Verdict, Is.EqualTo("UNVERIFIED"), "the honest default, not an error state");
            Assert.That(filed.VerdictSource, Is.EqualTo("NONE"));
        });
    }

    [Test]
    public async Task Verdict_Should_RecordAClaimAsExternalWhateverItClaims_When_AVerdictIsSent()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking, ProposalBodies.Claiming("Refund a payment", "GROUNDED"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.Verdict, Is.EqualTo("GROUNDED"));
            Assert.That(filed.VerdictSource, Is.EqualTo("EXTERNAL"), "TCMS cannot see that agent's critic, so its claim is external for ever");
        });
    }

    [Test]
    public async Task Verdict_Should_RecordUnverifiedAsAnAssertion_When_TheCallerClaimsIt()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking, ProposalBodies.Claiming("Refund a payment", "UNVERIFIED"), null, HttpStatusCode.Created, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.Verdict, Is.EqualTo("UNVERIFIED"));
            Assert.That(filed.VerdictSource, Is.EqualTo("EXTERNAL"), "both store UNVERIFIED; the source tells the reviewer whether anybody looked");
        });
    }

    [Test]
    public async Task Verdict_Should_DeriveTheSourceAndNeverBindIt_When_ACallerClaimsTcmsVerifiedIt()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.Claiming("Refund a payment", "GROUNDED", ("verdictSource", "TCMS_VERIFIED")),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var stored = await CaseWrites.ProposalColumnAsync(crew.Acme, filed.Id, "verdict_source", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(filed.VerdictSource, Is.EqualTo("EXTERNAL"), "any MCP client could otherwise mint verified coverage");
            Assert.That(stored, Is.EqualTo("EXTERNAL"), "the value a caller sent must never reach the column");
        });
    }

    [Test]
    public async Task Verdict_Should_StoreGroundingVerbatim_When_TheEvidenceHasMembersTheProductHasNotThoughtOf()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.Claiming(
                "Refund a payment",
                "PARTIAL",
                (
                    "grounding",
                    new
                    {
                        steps = new[] { new { n = 1, rejected = "invented an API" } },
                        unverified_claims = new[] { "the refund window is 30 days" },
                    })),
            null,
            HttpStatusCode.Created,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.Grounding!.UnverifiedClaims, Is.EqualTo(new[] { "the refund window is 30 days" }));
            Assert.That(filed.Grounding.Steps[0].Rejected, Is.EqualTo("invented an API"), "a schema here would refuse the parts this product has not thought of");
        });
    }

    [Test]
    public async Task Verdict_Should_NotMarkTheProposalFiledByAnAgent_When_ASessionFilesIt()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, HttpStatusCode.Created, Cancellation);

        Assert.That(filed.FiledByAgent, Is.False, "the flag changes the reviewer's reading, and a session must not set it");
    }

    [Test]
    public async Task Body_Should_Answer400NamingTheCase_When_TheCaseIsMissing()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, "{}", null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Body(response), Does.Contain("testCase"));
    }

    [Test]
    public async Task Body_Should_Answer400NamingTheTitle_When_TheTitleIsBlank()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.BlankTitle(), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "the queue has nothing to render a row with");
        Assert.That(ApiClient.Body(response), Does.Contain("testCase.title"));
    }

    [Test]
    public async Task Body_Should_FileTheProposal_When_ItNamesASuiteThatNoLongerExists()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(
            crew.Banking, ProposalBodies.NamingASuite("Refund a payment", Ids.NewId()), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), "validation waits for accept, against the project as it is then; the cost is real and the right way round");
    }

    [Test]
    public async Task Body_Should_ReadBackAsTheCaseInputItWasSentAs_When_TheProposalIsFiled()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.WithSteps("Refund a payment", "Prove the refund lands", ["Open the order", "Refund it"]),
            null,
            HttpStatusCode.Created,
            Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(filed.TestCase.Objective, Is.EqualTo("Prove the refund lands"));
            Assert.That(filed.TestCase.Steps, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task Replay_Should_AnswerTheOriginalAndFileNothing_When_ARetryCarriesTheKey()
    {
        var first = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), "batch-7", Cancellation);
        var retry = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), "batch-7", Cancellation);

        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created), first.Content);
        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
        var filed = await CaseWrites.RowCountAsync(crew.Acme, "ai_proposal", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Deserialize<AiProposalDto>(retry).Id, Is.EqualTo(ApiClient.Deserialize<AiProposalDto>(first).Id));
            Assert.That(filed, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Replay_Should_CarryNoLocation_When_NothingWasFiledByTheRequest()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), "batch-7", HttpStatusCode.Created, Cancellation);

        var retry = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), "batch-7", Cancellation);

        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), retry.Content);
        Assert.That(ApiClient.Header(retry, "Location"), Is.Null);
    }

    [Test]
    public async Task Replay_Should_AnswerTheOriginalRatherThan400_When_TheRetrysPayloadDrifted()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), "batch-7", HttpStatusCode.Created, Cancellation);

        var retry = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, "{}", "batch-7", Cancellation);

        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the lookup runs before validation: the client is asking did my intent land");
        Assert.That(await CaseWrites.RowCountAsync(crew.Acme, "ai_proposal", Cancellation), Is.EqualTo(1));
    }

    [Test]
    public async Task Replay_Should_TreatABlankKeyAsNoKey_When_TwoProposalsCarryOne()
    {
        var one = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund one"), "  ", Cancellation);
        var two = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund two"), "  ", Cancellation);

        Assert.That(one.StatusCode, Is.EqualTo(HttpStatusCode.Created), one.Content);
        Assert.That(two.StatusCode, Is.EqualTo(HttpStatusCode.Created), two.Content);
        Assert.That(await CaseWrites.RowCountAsync(crew.Acme, "ai_proposal", Cancellation), Is.EqualTo(2), "an empty string stored as a key is one key every misconfigured client replays against");
    }

    [Test]
    public async Task Replay_Should_Answer400NamingTheHeader_When_TheKeyIsOverTheCap()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), new string('k', 201), Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), response.Content);
        Assert.That(ApiClient.Body(response), Does.Contain("Idempotency-Key"));
    }
}
