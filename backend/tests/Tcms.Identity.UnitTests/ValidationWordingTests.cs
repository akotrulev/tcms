using Tcms.Http;

namespace Tcms.Identity.UnitTests;

/// <summary>The sentence four of this module's refusals share with the Java (plan 033 W1-06).</summary>
[TestFixture]
public sealed class ValidationWordingTests
{
    private const string Sentence = "Some of the details need correcting.";

    private static readonly Dictionary<string, IReadOnlyList<string>> Errors = new() { ["name"] = ["must not be blank"] };

    [Test]
    public void Should_SayTheDetailsNeedCorrecting_When_ATeamIsInvalid() =>
        Assert.That(((ProblemResult)TeamEndpoints.Render(new TeamWrite.Invalid(Errors))).Problem.Detail, Is.EqualTo(Sentence));

    [Test]
    public void Should_SayTheDetailsNeedCorrecting_When_ATokenIsInvalid() =>
        Assert.That(((ProblemResult)ApiTokenEndpoints.Render(new ApiTokenOutcome.Invalid(Errors))).Problem.Detail, Is.EqualTo(Sentence));

    [Test]
    public void Should_SayTheDetailsNeedCorrecting_When_AnAssistantIsInvalid() =>
        Assert.That(((ProblemResult)AssistantEndpoints.Render(new AssistantOutcome.Invalid(Errors))).Problem.Detail, Is.EqualTo(Sentence));

    [Test]
    public void Should_SayTheDetailsNeedCorrecting_When_AnIdentityProviderIsInvalid() =>
        Assert.That(
            ((ProblemResult)IdentityProviderEndpoints.Respond(new IdentityProviderOutcome.Invalid(Errors))).Problem.Detail,
            Is.EqualTo(Sentence));
}
