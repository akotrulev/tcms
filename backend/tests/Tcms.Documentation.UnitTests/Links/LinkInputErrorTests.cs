using Microsoft.AspNetCore.Http;
using Tcms.Documentation.Links;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Documentation.UnitTests.Links;

/// <summary>What a block link and an issue link report as wrong, and the statuses the issue link alone answers with.</summary>
[TestFixture]
public sealed class LinkInputErrorTests
{
    private static readonly Guid Some = new("00000000-0000-0000-0000-000000000001");

    [Test]
    public void Should_NameEveryMissingMember_When_ABlockLinkSaysNothingUsable() =>
        Assert.That(BlockLinkService.InputErrors(null, null, null).Keys, Is.EquivalentTo(new[] { "sourceType", "sourceId", "relationship" }));

    [Test]
    public void Should_ReportNothing_When_ABlockLinkIsWhole() =>
        Assert.That(BlockLinkService.InputErrors("TEST_CASE", Some, "VERIFIES"), Is.Empty);

    [Test]
    public void Should_NameEveryMissingMember_When_AnIssueLinkSaysNothingUsable() =>
        Assert.That(
            IssueLinkService.InputErrors(null, " ".Trim(), "Give the address of the issue.").Keys,
            Is.EquivalentTo(new[] { "bindingId", "issueId", "url" }));

    [Test]
    public void Should_ReportNothing_When_AnIssueLinkIsWhole() =>
        Assert.That(IssueLinkService.InputErrors(Some, "10001", null), Is.Empty);

    [Test]
    public void Should_NameThePermissionAndItsScope_When_AnIssueLinkIsForbidden()
    {
        var answer = (ProblemResult)IssueLinkEndpoints.Refusal(new LinkWrite<IssueLink>.Forbidden());

        Assert.That(
            (answer.Problem.Status, answer.Problem.Permission, answer.Problem.Scope),
            Is.EqualTo((403, "project:contribute", (ProblemScope?)ProblemScope.PROJECT)));
    }

    [Test]
    public void Should_Answer409_When_TheIssueIsAlreadyLinked()
    {
        var answer = (ProblemResult)IssueLinkEndpoints.Refusal(new LinkWrite<IssueLink>.Duplicate());

        Assert.That((answer.Problem.Status, answer.Problem.Title), Is.EqualTo((409, "Already linked")));
    }

    [Test]
    public void Should_Answer400_When_TheIssueLinkIsInvalid() =>
        Assert.That(
            ((ProblemResult)IssueLinkEndpoints.Refusal(new LinkWrite<IssueLink>.Invalid(IssueLinkService.InputErrors(null, "1", null))))
                .Problem.Status,
            Is.EqualTo(400));

    [Test]
    public void Should_AnswerABodilessNotFound_When_TheCaseIsUnreachable() =>
        Assert.That(
            ((IStatusCodeHttpResult)IssueLinkEndpoints.Refusal(new LinkWrite<IssueLink>.NotFound())).StatusCode, Is.EqualTo(404));

    [Test]
    public void Should_Throw_When_ASuccessIsRoutedToTheIssueRefusals() =>
        Assert.That(() => IssueLinkEndpoints.Refusal(new LinkWrite<IssueLink>.Deleted()), Throws.InvalidOperationException);
}
