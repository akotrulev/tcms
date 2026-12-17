namespace Tcms.Identity.UnitTests;

/// <summary>The Java <c>PasswordPolicy</c>'s three refusals and its one acceptance, at their boundaries.</summary>
[TestFixture]
public sealed class PasswordPolicyTests
{
    private readonly PasswordPolicy policy = new();

    [TestCase(null)]
    [TestCase("")]
    public void Should_RequireAPassword_When_NoneIsGiven(string? password)
    {
        Assert.That(policy.RejectionReason(password), Is.EqualTo("A password is required."));
    }

    [Test]
    public void Should_RefuseIt_When_ItIsOneCharacterShort()
    {
        Assert.That(policy.RejectionReason("elevenchars"), Is.EqualTo("The password must be at least 12 characters."));
    }

    [Test]
    public void Should_AcceptIt_When_ItIsExactlyTheMinimum()
    {
        Assert.That(policy.RejectionReason("twelve-chars"), Is.Null);
    }

    [Test]
    public void Should_AcceptIt_When_ItIsExactlySeventyTwoBytes()
    {
        Assert.That(policy.RejectionReason(new string('a', 72)), Is.Null);
    }

    [Test]
    public void Should_RefuseRatherThanTruncate_When_MultiByteCharactersPassSeventyTwoBytes()
    {
        var reason = policy.RejectionReason(new string('é', 37));

        Assert.That(reason, Does.StartWith("The password must be at most 72 bytes (this one is 74)."),
            "37 characters, 74 bytes: bcrypt would read only the first 72");
    }
}
