using System.Text.Json;
using Tcms.Documentation.Links;
using Tcms.Http;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary><c>repository.proposal_accepted</c> as this module reads the document its producer writes.</summary>
[TestFixture]
public sealed class ProposalAcceptedPayloadTests
{
    [Test]
    public void Should_ReadEveryClaim_When_TheProducersDocumentArrives()
    {
        const string written = """
            {"proposalId":"00000000-0000-0000-0000-000000000001","projectId":"00000000-0000-0000-0000-000000000002",
             "caseId":"00000000-0000-0000-0000-000000000003","acceptedBy":"00000000-0000-0000-0000-000000000004",
             "verifies":[{"pageId":"00000000-0000-0000-0000-000000000005","blockId":"00000000-0000-0000-0000-000000000006"},
                         {"pageId":"00000000-0000-0000-0000-000000000005","blockId":"00000000-0000-0000-0000-000000000007",
                          "relationship":"REFERENCES"}]}
            """;

        var payload = JsonSerializer.Deserialize<ProposalAcceptedPayload>(written, TcmsJson.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(payload.CaseId.ToString(), Does.EndWith("3"));
            Assert.That(payload.AcceptedBy.ToString(), Does.EndWith("4"));
            Assert.That(payload.Verifies.Select(target => target.Relationship), Is.EqualTo(new[] { null, "REFERENCES" }));
        });
    }

    [Test]
    public void Should_ReadTheDocument_When_ItAlsoNamesTheIssueTheCaseWasProposedFor()
    {
        const string written = """
            {"proposalId":"00000000-0000-0000-0000-000000000001","projectId":"00000000-0000-0000-0000-000000000002",
             "caseId":"00000000-0000-0000-0000-000000000003","acceptedBy":"00000000-0000-0000-0000-000000000004",
             "verifies":[],"issueId":"00000000-0000-0000-0000-000000000008"}
            """;

        var payload = JsonSerializer.Deserialize<ProposalAcceptedPayload>(written, TcmsJson.Options)!;

        Assert.Multiple(() =>
        {
            Assert.That(payload.CaseId.ToString(), Does.EndWith("3"));
            Assert.That(payload.Verifies, Is.Empty);
        });
    }
}
