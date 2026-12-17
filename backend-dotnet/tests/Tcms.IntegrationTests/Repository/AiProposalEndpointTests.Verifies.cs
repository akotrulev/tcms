using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Repository;

/// <summary>
/// The requirements a proposal claims to verify, and the links they become (Java nested class <c>Verifies</c>). A claim names a documentation page and one of its blocks; filing
/// stores it as sent, accept checks it against the project as it is then and records <c>repository.proposal_accepted</c>, and the documentation module's handler turns it into a
/// <c>doc_link</c>. Every test that builds a page through <c>POST /doc-pages</c>, reads its links back through <c>GET /doc-pages/{pageId}</c> or waits for the event to reach its
/// consumer is <c>Awaits-029</c> (plan 027 §2): eight of them, the Java tests that call its <c>page</c>, <c>linksOn</c> and <c>deliver</c> helpers. The Java ran the dispatcher by
/// hand; here <see cref="OutboxDelivery"/> waits on the target's own, which on compose's Java is one tick of <c>tcms.outbox.interval</c> (a minute).
/// </summary>
public sealed partial class AiProposalEndpointTests
{
    private const string AcceptedEvent = "repository.proposal_accepted";

    private OutboxDelivery Delivery => new(CaseWrites);

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_CarryTheClaimsBackExactlyAsFiled_When_AProposalClaimsOneBlock()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days", "Nothing is charged"], Cancellation);

        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, null),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var read = await Api.AiProposals(engineer).GetAsync(crew.Banking, filed.Id, HttpStatusCode.OK, Cancellation);
        Assert.That(read.Verifies, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(read.Verifies[0].PageId, Is.EqualTo(spec.Id));
            Assert.That(read.Verifies[0].BlockId, Is.EqualTo(spec.Blocks[0].Id));
            Assert.That(read.Verifies[0].Relationship, Is.Null, "stored as sent: the default is the link path's, applied when the row is written");
        });
    }

    [Test]
    public async Task Verifies_Should_ServeTheEmptyArrayAndNeverAnAbsentField_When_NothingIsClaimed()
    {
        var response = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), response.Content);
        Assert.Multiple(() =>
        {
            Assert.That(new ServedJson(ApiClient.Body(response)).Names(), Does.Contain("verifies"), "AiProposal.verifies is in the contract's required array");
            Assert.That(ApiClient.Deserialize<AiProposalDto>(response).Verifies, Is.Empty);
        });
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_BeFiledAndRefusedAtAccept_When_TheClaimNamesABlockThatIsGone()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, Ids.NewId(), null),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var refused = await Api.AiProposals(engineer).AcceptRawAsync(crew.Banking, filed.Id, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        var status = await CaseWrites.ProposalColumnAsync(crew.Acme, filed.Id, "status", Cancellation);
        var cases = await CaseWrites.RowCountAsync(crew.Acme, "test_case", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(refused), Does.Contain("verifies[0].blockId"), "indexed, because one of twelve is gone is not something a reviewer can act on");
            Assert.That(status, Is.EqualTo("PENDING"), "a failed accept decides nothing");
            Assert.That(cases, Is.Zero, "the check runs before the create, so a proposal becomes a case with all its links or stays a proposal");
        });
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_Answer400_When_TheBlockIsOnAnotherPageOfTheProject()
    {
        var refunds = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days"], Cancellation);
        var charges = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Charges", ["A charge is authorised before capture"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, refunds.Id, charges.Blocks[0].Id, null),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var refused = await Api.AiProposals(engineer).AcceptRawAsync(crew.Banking, filed.Id, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.Body(refused), Does.Contain("verifies[0].blockId"), "a block resolves against the page it belongs to and nothing else");
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_Answer400AtFileTime_When_TheRelationshipIsOutsideTheThree()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days"], Cancellation);

        var refused = await Api.AiProposals(engineer).FileRawAsync(
            crew.Banking, ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, "COVERS"), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "a vocabulary of three fixed words is what can be judged without the project's state");
        var proposals = await CaseWrites.RowCountAsync(crew.Acme, "ai_proposal", Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(ApiClient.Body(refused), Does.Contain("verifies[0].relationship"));
            Assert.That(proposals, Is.Zero);
        });
    }

    [Test]
    public async Task Verifies_Should_Answer400AtFileTime_When_AClaimHasNoBlockId()
    {
        var refused = await Api.AiProposals(engineer).FileRawAsync(crew.Banking, ProposalBodies.ClaimWithoutBlock("Refund", Ids.NewId()), null, Cancellation);

        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), refused.Content);
        Assert.That(ApiClient.Body(refused), Does.Contain("verifies[0].blockId"), "the only shape check made at file time");
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_LinkTheCaseToTheClaimedBlockOnly_When_APersonAccepts()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days", "Nothing is charged"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, null),
            null,
            HttpStatusCode.Created,
            Cancellation);
        var created = await Api.AiProposals(engineer).AcceptAsync(crew.Banking, filed.Id, HttpStatusCode.Created, Cancellation);
        await Delivery.AwaitSentAsync(crew.Acme, AcceptedEvent, 1, Cancellation);

        var page = await Api.DocPages(engineer).GetAsync(crew.Banking, spec.Id, Cancellation);

        Assert.That(page.Blocks[0].Links, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(page.Blocks[0].Links[0].SourceType.ToString(), Is.EqualTo("TEST_CASE"));
            Assert.That(page.Blocks[0].Links[0].SourceKey, Is.EqualTo(created.Key));
            Assert.That(page.Blocks[0].Links[0].Relationship.ToString(), Is.EqualTo("VERIFIES"), "absent means VERIFIES, the contract's default and the column's");
            Assert.That(page.Blocks[1].Links, Is.Empty, "a page-wide link would make every statement on the page read as covered");
        });
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_WriteTheRelationshipSent_When_TwoClaimsBecomeTwoLinks()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days", "Nothing is charged"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifyingTwice("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, spec.Blocks[1].Id, "REFERENCES"),
            null,
            HttpStatusCode.Created,
            Cancellation);
        await Api.AiProposals(engineer).AcceptAsync(crew.Banking, filed.Id, HttpStatusCode.Created, Cancellation);
        await Delivery.AwaitSentAsync(crew.Acme, AcceptedEvent, 1, Cancellation);

        var page = await Api.DocPages(engineer).GetAsync(crew.Banking, spec.Id, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Blocks[0].Links[0].Relationship.ToString(), Is.EqualTo("VERIFIES"));
            Assert.That(page.Blocks[1].Links[0].Relationship.ToString(), Is.EqualTo("REFERENCES"), "only VERIFIES is coverage; the other two are claims somebody chose not to state as proof, and the handler must not flatten them");
        });
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_WriteOneLink_When_TheEventIsDeliveredTwice()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, null),
            null,
            HttpStatusCode.Created,
            Cancellation);
        await Api.AiProposals(engineer).AcceptAsync(crew.Banking, filed.Id, HttpStatusCode.Created, Cancellation);
        await Delivery.AwaitSentAsync(crew.Acme, AcceptedEvent, 1, Cancellation);
        await Seed.OutboxRequeuedAsync(crew.Acme, AcceptedEvent, Cancellation);
        await Delivery.AwaitSentAsync(crew.Acme, AcceptedEvent, 1, Cancellation);

        var page = await Api.DocPages(engineer).GetAsync(crew.Banking, spec.Id, Cancellation);

        Assert.That(page.Blocks[0].Links, Has.Count.EqualTo(1), "delivery is at least once: what answers a repeat is the link path's own rule that re-asserting a recorded fact is not an error");
    }

    [Test]
    public async Task Verifies_Should_RecordNoEventAtAll_When_AProposalClaimsNothing()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Full("Refund", crew.Payments), null, HttpStatusCode.Created, Cancellation);

        await Api.AiProposals(engineer).AcceptAsync(crew.Banking, filed.Id, HttpStatusCode.Created, Cancellation);

        var events = await CaseWrites.OutboxEventTypesAsync(crew.Acme, Cancellation);
        Assert.That(events, Does.Not.Contain(AcceptedEvent), "an event whose handler would iterate an empty list is a delivery cycle to do nothing");
    }

    [Test]
    [Category("Awaits-029")]
    public async Task Verifies_Should_LoseTheLinkAndKeepTheCase_When_ThePageIsDeletedBetweenAcceptAndDelivery()
    {
        var spec = await Api.DocPages(engineer).CreateAsync(crew.Banking, "Refunds", ["A refund lands within 30 days"], Cancellation);
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.FullVerifying("Refund a payment", crew.Payments, spec.Id, spec.Blocks[0].Id, null),
            null,
            HttpStatusCode.Created,
            Cancellation);
        await Api.AiProposals(engineer).AcceptAsync(crew.Banking, filed.Id, HttpStatusCode.Created, Cancellation);
        await Seed.DocPageDeletedAsync(crew.Acme, spec.Id, Cancellation);

        await Delivery.AwaitSentAsync(crew.Acme, AcceptedEvent, 1, Cancellation);

        var cases = await CaseWrites.RowCountAsync(crew.Acme, "test_case", Cancellation);
        Assert.That(cases, Is.EqualTo(1), "retrying cannot make a deleted page exist, so throwing would exhaust the row into DEAD meaning this event was fine; the case stays");
    }
}
