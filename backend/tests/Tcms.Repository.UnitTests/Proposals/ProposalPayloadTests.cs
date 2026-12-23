using Tcms.Repository.Persistence;
using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>A stored payload read back as a case request, or null for one that no longer reads — the reviewer is told to reject it.</summary>
[TestFixture]
public sealed class ProposalPayloadTests
{
    private static AiProposal Stored(string payload) =>
        AiProposal.File(Guid.Empty, Guid.Empty, Guid.Empty, null, payload, "T", null, null, null, Guid.Empty, null, null, null, null, DateTimeOffset.UnixEpoch);

    [Test]
    public void Should_ReadTheCaseAsFiled() =>
        Assert.That(AiProposalDecisionService.ReadPayload(Stored("""{"title":"Pay by card","steps":[]}"""))?.Title, Is.EqualTo("Pay by card"));

    [Test]
    public void Should_BeNull_When_ThePayloadIsNotJson() =>
        Assert.That(AiProposalDecisionService.ReadPayload(Stored("{not json")), Is.Null);

    [Test]
    public void Should_BeNull_When_ThePayloadIsJsonNull() =>
        Assert.That(AiProposalDecisionService.ReadPayload(Stored("null")), Is.Null);
}
