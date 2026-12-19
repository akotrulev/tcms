using System.Text.Json;
using Microsoft.IdentityModel.JsonWebTokens;
using Tcms.Auth.Oidc;
using Tcms.Auth.Social;
using Tcms.Identity;
using WireProvider = Tcms.Http.Contract.SocialProvider;

namespace Tcms.Auth.UnitTests.Federation;

/// <summary>The small rules the flows share: what counts as a third party's failure, and how claims and providers read.</summary>
[TestFixture]
public sealed class FederationValuesTests
{
    private static JsonWebToken Unsigned(string payload) =>
        new(new JsonWebTokenHandler().CreateToken(payload));

    [Test]
    public void Should_CountAnUnreachableServer_When_ACallFails() =>
        Assert.That(OutboundFailure.IsOne(new HttpRequestException("refused"), CancellationToken.None), Is.True);

    [Test]
    public void Should_CountAnUnreadableAnswer_When_TheBodyIsNotJson() =>
        Assert.That(OutboundFailure.IsOne(new JsonException("bad"), CancellationToken.None), Is.True);

    [Test]
    public void Should_CountATimeout_When_TheCallerDidNotCancel() =>
        Assert.That(OutboundFailure.IsOne(new TaskCanceledException("timed out"), CancellationToken.None), Is.True);

    [Test]
    public void Should_NotCountShutdown_When_TheCallerCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.That(OutboundFailure.IsOne(new OperationCanceledException(cancelled.Token), cancelled.Token), Is.False);
    }

    [Test]
    public void Should_NotCountABug_When_ItIsNoThirdPartysDoing() =>
        Assert.That(OutboundFailure.IsOne(new NullReferenceException(), CancellationToken.None), Is.False);

    [TestCase("""{"email_verified":true}""", true)]
    [TestCase("""{"email_verified":false}""", false)]
    [TestCase("""{"email_verified":"true"}""", true)]
    [TestCase("""{"email_verified":"TRUE"}""", true)]
    [TestCase("""{"email_verified":"yes"}""", false)]
    [TestCase("""{}""", false)]
    public void Should_ReadVerifiedOnlyWhenRecognisablyTrue_When_TheClaimIsReadEitherWay(string payload, bool verified) =>
        Assert.That(IdTokenClaims.EmailVerified(Unsigned(payload)), Is.EqualTo(verified));

    [Test]
    public void Should_ReadNoText_When_TheClaimIsAbsent() => Assert.That(IdTokenClaims.Text(Unsigned("{}"), "email"), Is.Null);

    [TestCase(SocialProviderKey.Github, WireProvider.GITHUB)]
    [TestCase(SocialProviderKey.Gitlab, WireProvider.GITLAB)]
    [TestCase(SocialProviderKey.Google, WireProvider.GOOGLE)]
    public void Should_NameTheContractsProvider_When_OneIsAnswered(SocialProviderKey provider, WireProvider wire) =>
        Assert.That(SocialProviders.Wire(provider), Is.EqualTo(wire));

    [Test]
    public void Should_Refuse_When_TheProviderIsNoneOfThree() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => SocialProviders.Wire((SocialProviderKey)99));
}
