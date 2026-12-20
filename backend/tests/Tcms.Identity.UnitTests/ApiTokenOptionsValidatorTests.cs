namespace Tcms.Identity.UnitTests;

[TestFixture]
public sealed class ApiTokenOptionsValidatorTests
{
    [TestCase(0, true)]
    [TestCase(3600, true)]
    [TestCase(-1, false)]
    public void Should_RefuseOnlyANegativeResolution_When_TheOptionsAreValidated(int seconds, bool valid)
    {
        var options = new ApiTokenOptions { LastUsedResolution = TimeSpan.FromSeconds(seconds) };

        Assert.That(new ApiTokenOptionsValidator().Validate(null, options).Succeeded, Is.EqualTo(valid));
    }
}
