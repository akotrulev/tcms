using Microsoft.Extensions.Options;

namespace Tcms.Auth.UnitTests;

/// <summary>
/// The signing secret refuses the residue a shell default leaves behind. Ported from
/// <c>backend/src/test/java/com/tcms/auth/JwtPropertiesTest.java</c>; its <c>theRefusedKeyIsTheOneThatShipped</c> read the
/// Java <c>application.yml</c>, which the .NET tree does not depend on — the key is pinned here as the literal it was.
/// </summary>
[TestFixture]
public sealed class JwtOptionsTests
{
    private const string Generated = "3q2+7wABAgMEBQYHCAkKCwwNDg8QERITFBUWFxgZGhscHR4fICEiIyQlJicoKSo";

    [Test]
    public void Should_RefuseToStart_When_TheKeyIsTheOneThatShipped()
    {
        Assert.That(Validate(Secret("?a JWT signing secret of at least 32 characters is required")).Failed, Is.True);
    }

    [TestCase("?this text is long enough to clear the size check")]
    [TestCase("-this text is long enough to clear the size check")]
    public void Should_RefuseToStart_When_TheKeyIsAShellDefaultsResidue(string residue)
    {
        Assert.That(Validate(Secret(residue)).FailureMessage, Does.Contain("`?` or `-`"));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void Should_RefuseToStart_When_TheKeyIsMissing(string missing)
    {
        Assert.That(Validate(Secret(missing)).FailureMessage, Does.Contain("is required and has no default"));
    }

    [Test]
    public void Should_RefuseToStart_When_TheKeyIsShorterThanTheHashBlock()
    {
        Assert.That(Validate(Secret(new string('k', 31))).FailureMessage, Does.Contain("at least 32 characters"));
    }

    [Test]
    public void Should_Start_When_TheKeyIsGenerated()
    {
        Assert.That(Validate(Secret(Generated)).Succeeded, Is.True);
    }

    [Test]
    public void Should_ReportEveryFailure_When_SeveralSettingsAreWrong()
    {
        var result = Validate(new JwtOptions { Secret = string.Empty, Issuer = " ", Ttl = TimeSpan.Zero });

        Assert.That(result.Failures, Has.Exactly(3).Items);
    }

    [TestCase(false, 8)]
    [TestCase(true, 720)]
    public void Should_LastTheConfiguredTime_When_RememberMeIsChosenOrNot(bool rememberMe, int expectedHours)
    {
        Assert.That(new JwtOptions().TtlFor(rememberMe), Is.EqualTo(TimeSpan.FromHours(expectedHours)));
    }

    private static JwtOptions Secret(string secret) => new() { Secret = secret };

    private static ValidateOptionsResult Validate(JwtOptions options) => new JwtOptionsValidator().Validate(null, options);
}
