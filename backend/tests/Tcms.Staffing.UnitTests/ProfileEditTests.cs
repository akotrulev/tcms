namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class ProfileEditTests
{
    [TestCase(0, "0")]
    [TestCase(37.5, "37.5")]
    [TestCase(80, "80")]
    public void Should_KeepTheHoursAsSent_When_TheyAreWithinTheRange(double sent, string kept) =>
        Assert.That(Validate(sent).Edit?.WeeklyHours.ToString(System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(kept));

    [TestCase(-0.01)]
    [TestCase(80.01)]
    [TestCase(1e300)]
    [TestCase(double.NaN)]
    public void Should_RefuseTheHours_When_TheyAreOutsideTheRange(double sent) =>
        Assert.That(Validate(sent).Refusal, Is.EqualTo(("weeklyHours", "Contracted hours run from 0 to 80 a week.")));

    [Test]
    public void Should_AskForTheHours_When_NoneAreSent() =>
        Assert.That(Validate(null).Refusal?.Message, Does.StartWith("Say how many hours a week this person is contracted for."));

    private static (ProfileEdit? Edit, (string Field, string Message)? Refusal) Validate(double? hours) =>
        ProfileEdit.Validate(new PersonProfileBody(hours, "Engineer", "Sofia", new DateOnly(2020, 1, 1)));
}
