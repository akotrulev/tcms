using Tcms.Http.Contract;

namespace Tcms.Staffing.UnitTests;

[TestFixture]
public sealed class AbsenceEditTests
{
    private static readonly DateOnly Mon = new(2026, 9, 7);
    private static readonly AbsenceBody Whole = new(Mon, Mon, "LEAVE", null, "Moving house");

    [Test]
    public void Should_TakeTheWholeDay_When_NoFractionIsSent() =>
        Assert.That(AbsenceEdit.Validate(Whole).Edit, Is.EqualTo(new AbsenceEdit(Mon, Mon, AbsenceKind.LEAVE, 1m, "Moving house")));

    [TestCase(0.25)]
    [TestCase(1)]
    public void Should_TakeTheFraction_When_ItIsFromAQuarterToTheWholeDay(double sent) =>
        Assert.That(
            AbsenceEdit.Validate(Whole with { DayFraction = sent }).Edit?.DayFraction,
            Is.EqualTo(Tcms.Http.TcmsDecimal.FromDouble(sent)));

    [TestCase(0.24)]
    [TestCase(1.01)]
    [TestCase(1e300)]
    public void Should_RefuseTheFraction_When_ItIsOutsideADay(double sent) =>
        Assert.That(AbsenceEdit.Validate(Whole with { DayFraction = sent }).Refusal?.Field, Is.EqualTo("dayFraction"));

    [Test]
    public void Should_AskForBothDays_When_TheLastIsNotSent() =>
        Assert.That(
            AbsenceEdit.Validate(Whole with { EndsOn = null }).Refusal,
            Is.EqualTo(("startsOn", "An absence needs a first and a last day.")));

    [Test]
    public void Should_AskForBothDays_When_TheFirstIsNotSent() =>
        Assert.That(AbsenceEdit.Validate(Whole with { StartsOn = null }).Refusal?.Field, Is.EqualTo("startsOn"));

    [Test]
    public void Should_RefuseTheRange_When_ItEndsBeforeItStarts() =>
        Assert.That(
            AbsenceEdit.Validate(Whole with { EndsOn = Mon.AddDays(-1) }).Refusal,
            Is.EqualTo(("endsOn", "The last day cannot be before the first.")));

    [Test]
    public void Should_AskForTheKind_When_NoneIsSent() =>
        Assert.That(
            AbsenceEdit.Validate(Whole with { Kind = null }).Refusal, Is.EqualTo(("kind", "Say what kind of absence this is.")));

    [TestCase(null, true)]
    [TestCase("SICK", true)]
    [TestCase("sick", false)]
    [TestCase("SABBATICAL", false)]
    public void Should_ReadOnlyTheContractsKinds_When_OneIsSent(string? kind, bool readable) =>
        Assert.That((Whole with { Kind = kind }).HasReadableKind(), Is.EqualTo(readable));
}
