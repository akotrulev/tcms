using System.Text.Json;
using System.Text.Json.Nodes;
using Tcms.Http;
using Tcms.Repository.Proposals;

namespace Tcms.Repository.UnitTests.Proposals;

/// <summary>The member names of <c>repository.proposal_accepted</c>'s payload: a wire format the documentation module reads in its own type (plan 025 D36).</summary>
[TestFixture]
public sealed class ProposalAcceptedEventTests
{
    [Test]
    public void Should_SerializeTheJavaMemberNames()
    {
        var page = Guid.Parse("0193f000-0000-7000-8000-00000000f401");
        var block = Guid.Parse("0193f000-0000-7000-8000-00000000f402");
        var payload = new ProposalAcceptedEvent(
            Guid.Parse("0193f000-0000-7000-8000-00000000f403"),
            Guid.Parse("0193f000-0000-7000-8000-00000000f404"),
            Guid.Parse("0193f000-0000-7000-8000-00000000f405"),
            Guid.Parse("0193f000-0000-7000-8000-00000000f406"),
            [new ProposalClaim(page, block, "VERIFIES")],
            Guid.Parse("0193f000-0000-7000-8000-00000000f407"));

        var json = JsonNode.Parse(JsonSerializer.Serialize(payload, TcmsJson.Options))!.AsObject();

        Assert.Multiple(() =>
        {
            Assert.That(json.Select(member => member.Key), Is.EquivalentTo(new[] { "proposalId", "projectId", "caseId", "acceptedBy", "verifies", "issueId" }));
            Assert.That(json["verifies"]![0]!.AsObject().Select(member => member.Key), Is.EquivalentTo(new[] { "pageId", "blockId", "relationship" }));
        });
    }

    [Test]
    public void Should_BeRecordedAgainstTheAiProposalAggregate() =>
        Assert.That(ProposalAcceptedEvent.Aggregate, Is.EqualTo("ai_proposal"));
}
