using Microsoft.AspNetCore.Http;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity.UnitTests;

/// <summary>How the team, API-token and assistant outcomes become responses — the statuses and the refusals' wording.</summary>
[TestFixture]
public sealed class B6EndpointRenderingTests
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> SomeErrors =
        new Dictionary<string, IReadOnlyList<string>> { ["name"] = ["Enter a name for the team."] };

    private static IEnumerable<TestCaseData> TeamOutcomes()
    {
        yield return new TestCaseData(new TeamWrite.Deleted(), 204).SetName("Team_Deleted_204");
        yield return new TestCaseData(new TeamWrite.NotFound(), 404).SetName("Team_NotFound_404");
        yield return new TestCaseData(new TeamWrite.Forbidden(), 403).SetName("Team_Forbidden_403");
        yield return new TestCaseData(new TeamWrite.Invalid(SomeErrors), 400).SetName("Team_Invalid_400");
        yield return new TestCaseData(new TeamWrite.StillInUse(1, 0), 409).SetName("Team_StillInUse_409");
    }

    private static IEnumerable<TestCaseData> TokenOutcomes()
    {
        yield return new TestCaseData(new ApiTokenOutcome.Listed([]), 200).SetName("Token_Listed_200");
        yield return new TestCaseData(new ApiTokenOutcome.Revoked(), 204).SetName("Token_Revoked_204");
        yield return new TestCaseData(new ApiTokenOutcome.NotFound(), 404).SetName("Token_NotFound_404");
        yield return new TestCaseData(new ApiTokenOutcome.Forbidden(), 403).SetName("Token_Forbidden_403");
        yield return new TestCaseData(new ApiTokenOutcome.Invalid(SomeErrors), 400).SetName("Token_Invalid_400");
    }

    private static IEnumerable<TestCaseData> AssistantOutcomes()
    {
        yield return new TestCaseData(new AssistantOutcome.Listed([]), 200).SetName("Assistant_Listed_200");
        yield return new TestCaseData(new AssistantOutcome.Revoked(), 204).SetName("Assistant_Revoked_204");
        yield return new TestCaseData(new AssistantOutcome.NotFound(), 404).SetName("Assistant_NotFound_404");
        yield return new TestCaseData(new AssistantOutcome.Invalid(SomeErrors), 400).SetName("Assistant_Invalid_400");
    }

    [TestCaseSource(nameof(TeamOutcomes))]
    public void Should_AnswerTheStatus_When_ATeamOutcomeIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(TeamEndpoints.Render((TeamWrite)outcome)), Is.EqualTo(status));
    }

    [TestCaseSource(nameof(TokenOutcomes))]
    public void Should_AnswerTheStatus_When_ATokenOutcomeIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(ApiTokenEndpoints.Render((ApiTokenOutcome)outcome)), Is.EqualTo(status));
    }

    [TestCaseSource(nameof(AssistantOutcomes))]
    public void Should_AnswerTheStatus_When_AnAssistantOutcomeIsRendered(object outcome, int status)
    {
        Assert.That(StatusOf(AssistantEndpoints.Render((AssistantOutcome)outcome)), Is.EqualTo(status));
    }

    [Test]
    public void Should_NameTheTeamsPermission_When_ATeamWriteIsForbidden()
    {
        var problem = ((ProblemResult)TeamEndpoints.Render(new TeamWrite.Forbidden())).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Permission, Is.EqualTo("company:teams"));
            Assert.That(problem.Scope, Is.EqualTo(ProblemScope.COMPANY));
        });
    }

    [Test]
    public void Should_NameTheIssuePermission_When_ATokenCallIsForbidden()
    {
        Assert.That(((ProblemResult)ApiTokenEndpoints.Render(new ApiTokenOutcome.Forbidden())).Problem.Permission, Is.EqualTo("token:issue"));
    }

    [Test]
    public void Should_CountInTheSingular_When_OneGrantAndOneChildRemain()
    {
        var errors = TeamEndpoints.StillInUse(new TeamWrite.StillInUse(1, 1)).Problem.Errors;

        Assert.Multiple(() =>
        {
            Assert.That(errors?["grants"], Is.EqualTo(new[] { "1 role grant is made through this team. Revoke it first — deleting the team would revoke it silently." }));
            Assert.That(errors?["children"], Is.EqualTo(new[] { "1 team sits below this one. Move or delete it first." }));
        });
    }

    [Test]
    public void Should_CountInThePlural_When_SeveralGrantsAndChildrenRemain()
    {
        var errors = TeamEndpoints.StillInUse(new TeamWrite.StillInUse(3, 2)).Problem.Errors;

        Assert.Multiple(() =>
        {
            Assert.That(errors?["grants"], Is.EqualTo(new[] { "3 role grants are made through this team. Revoke them first — deleting the team would revoke them silently." }));
            Assert.That(errors?["children"], Is.EqualTo(new[] { "2 teams sit below this one. Move or delete them first." }));
        });
    }

    [Test]
    public void Should_NameOnlyTheChildren_When_NoGrantRemains()
    {
        Assert.That(TeamEndpoints.StillInUse(new TeamWrite.StillInUse(0, 2)).Problem.Errors?.Keys, Is.EqualTo(new[] { "children" }));
    }

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;
}
