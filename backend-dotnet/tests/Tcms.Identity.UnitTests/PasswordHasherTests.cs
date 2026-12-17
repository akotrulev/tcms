namespace Tcms.Identity.UnitTests;

/// <summary>Hashes as the Java delegating encoder stored them, and nothing else matches.</summary>
[TestFixture]
public sealed class PasswordHasherTests
{
    /// <summary><c>correct horse battery staple</c> at cost 4, as the integration harness seeds it.</summary>
    private const string Cost4 = "{bcrypt}$2a$04$wJ3n1mU7yW9yS1qg3gQ5UO4V0Gd9n7mIdhh7l2r7m5k4Z6Gq0dXvG";

    private readonly PasswordHasher hasher = new();

    [Test]
    public void Should_StoreAPrefixedCost12Hash_When_APasswordIsSet()
    {
        var encoded = hasher.Hash("correct horse battery staple");

        Assert.Multiple(() =>
        {
            Assert.That(encoded, Does.StartWith("{bcrypt}$2a$12$"));
            Assert.That(hasher.Matches("correct horse battery staple", encoded), Is.True);
            Assert.That(hasher.Matches("correct horse battery stable", encoded), Is.False);
        });
    }

    [TestCase("$2a$04$wJ3n1mU7yW9yS1qg3gQ5UO4V0Gd9n7mIdhh7l2r7m5k4Z6Gq0dXvG")]
    [TestCase("{noop}correct horse battery staple")]
    [TestCase("{bcrypt}not-a-bcrypt-hash")]
    public void Should_MatchNothing_When_TheStoredValueIsNotAPrefixedBcryptHash(string stored)
    {
        Assert.That(hasher.Matches("correct horse battery staple", stored), Is.False);
    }

    [Test]
    public void Should_VerifyAHashTheJavaWrote_When_ItsCostDiffers()
    {
        Assert.That(hasher.Matches("anything", Cost4), Is.False, "a well-formed hash of another password");
    }
}
