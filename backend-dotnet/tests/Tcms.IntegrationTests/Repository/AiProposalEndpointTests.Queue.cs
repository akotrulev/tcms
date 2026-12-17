using System.Net;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Repository;

/// <summary>The review queue and the single read of <see cref="AiProposalEndpointTests"/> (Java nested class <c>Queue</c>).</summary>
public sealed partial class AiProposalEndpointTests
{
    [Test]
    public async Task Queue_Should_DefaultToThePendingOnes_When_NoStatusIsAsked()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("First"), null, HttpStatusCode.Created, Cancellation);
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Second"), null, HttpStatusCode.Created, Cancellation);

        var page = await Api.AiProposals(engineer).ListAsync(crew.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(2));
            Assert.That(page.Items, Has.Count.EqualTo(2));
            Assert.That(page.Items[0].Status.ToString(), Is.EqualTo("PENDING"));
        });
    }

    [Test]
    public async Task Queue_Should_CarryTheVerdictAndItsSource_When_ARowIsServed()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Claiming("Refund", "GROUNDED"), null, HttpStatusCode.Created, Cancellation);

        var page = await Api.AiProposals(engineer).ListAsync(crew.Banking, null, HttpStatusCode.OK, Cancellation);

        var row = page.Items[0];
        Assert.Multiple(() =>
        {
            Assert.That(row.Verdict.ToString(), Is.EqualTo("GROUNDED"));
            Assert.That(row.VerdictSource.ToString(), Is.EqualTo("EXTERNAL"), "a row showing the verdict without its source shows a claim as a finding");
            Assert.That(row.CreatedBy!.DisplayName, Is.EqualTo("E. Engineer"), "resolved inside the read transaction: an unset company names nobody");
        });
    }

    [Test]
    public async Task Queue_Should_ReadTheStepCountOffThePayload_When_ARowIsServed()
    {
        await Api.AiProposals(engineer).FileAsync(
            crew.Banking, ProposalBodies.WithSteps("Refund", null, ["a", "b", "c"]), null, HttpStatusCode.Created, Cancellation);

        var page = await Api.AiProposals(engineer).ListAsync(crew.Banking, null, HttpStatusCode.OK, Cancellation);

        Assert.That(page.Items[0].StepCount, Is.EqualTo(3));
    }

    [Test]
    public async Task Queue_Should_ReturnNone_When_ADecidedStatusIsAskedForAndNothingIsDecided()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, HttpStatusCode.Created, Cancellation);

        var page = await Api.AiProposals(engineer).ListAsync(crew.Banking, "ACCEPTED", HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.Zero);
            Assert.That(page.Items, Is.Empty);
        });
    }

    [Test]
    public async Task Queue_Should_BePerProject_When_TheOtherProjectIsUngranted()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Minimal("Refund"), null, HttpStatusCode.Created, Cancellation);

        var response = await Api.AiProposals(engineer).ListRawAsync(crew.Locked, null, Cancellation);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "404 rather than an empty page, which does not tell them the project exists");
    }

    [Test]
    public async Task Queue_Should_ReadOneProposalBackWithItsGrounding_When_ItIsRead()
    {
        var filed = await Api.AiProposals(engineer).FileAsync(
            crew.Banking,
            ProposalBodies.Claiming("Refund", "PARTIAL", ("grounding", new { note = "checked" })),
            null,
            HttpStatusCode.Created,
            Cancellation);

        var read = await Api.AiProposals(engineer).GetAsync(crew.Banking, filed.Id, HttpStatusCode.OK, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(read.Id, Is.EqualTo(filed.Id));
            Assert.That(read.Grounding!.Note, Is.EqualTo("checked"));
            Assert.That(read.AcceptedCase, Is.Null, "nothing is accepted yet, and a pending proposal names no case");
        });
    }

    [Test]
    public async Task Queue_Should_AuditTheFilingWithTheDerivedSource_When_AProposalIsFiled()
    {
        await Api.AiProposals(engineer).FileAsync(crew.Banking, ProposalBodies.Claiming("Refund", "GROUNDED"), null, HttpStatusCode.Created, Cancellation);

        var actions = await CaseWrites.AuditActionsAsync(crew.Acme, Cancellation);
        var rows = await CaseWrites.AuditRowsAsync(crew.Acme, Cancellation);

        Assert.Multiple(() =>
        {
            Assert.That(actions, Is.EqualTo(new[] { "ai_proposal.filed" }));
            Assert.That(rows[0].Changes, Does.Contain("EXTERNAL"), "whether a claim of grounding came from outside is the fact an auditor looks for, and it is derived rather than sent");
        });
    }
}
