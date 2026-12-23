using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;
using Tcms.Tracker.Releases.Cases;

namespace Tcms.Tracker.UnitTests.Releases.Cases;

/// <summary><c>repository.proposal_accepted</c> as the tracker reads it, and what its handler does without asking the database.</summary>
[TestFixture]
public sealed class LinkProposedCaseHandlerTests
{
    private const string Written = """
        {"proposalId":"00000000-0000-0000-0000-000000000001","projectId":"00000000-0000-0000-0000-000000000002",
         "caseId":"00000000-0000-0000-0000-000000000003","acceptedBy":"00000000-0000-0000-0000-000000000004",
         "verifies":[]
        """;

    private static ProposedCaseAccepted Read(string document) =>
        JsonSerializer.Deserialize<ProposedCaseAccepted>(document, TcmsJson.Options)!;

    [Test]
    public void Should_ReadTheCaseAndTheIssue_When_TheDocumentNamesAnIssue()
    {
        var payload = Read(Written + ""","issueId":"00000000-0000-0000-0000-000000000008"}""");

        Assert.Multiple(() =>
        {
            Assert.That(payload.CaseId.ToString(), Does.EndWith("3"));
            Assert.That(payload.IssueId.ToString(), Does.EndWith("8"));
        });
    }

    [Test]
    public void Should_ReadNoIssue_When_TheDocumentWasRecordedWithoutOne() =>
        Assert.That(Read(Written + "}").IssueId, Is.Null);

    [Test]
    public async Task Should_AskTheDatabaseNothing_When_TheProposalNamedNoIssue()
    {
        await using var provider = TrackerServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<LinkProposedCaseHandler>();
        var message = new OutboxMessage(Guid.Empty, "ai_proposal", null, "repository.proposal_accepted", "{}");

        Assert.DoesNotThrowAsync(() => handler.HandleAsync(message, Read(Written + "}"), CancellationToken.None));
    }
}
