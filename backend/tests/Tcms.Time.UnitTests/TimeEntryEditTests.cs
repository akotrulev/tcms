using Tcms.Http.Contract;

namespace Tcms.Time.UnitTests;

[TestFixture]
public sealed class TimeEntryEditTests
{
    private static readonly DateOnly Day = new(2026, 9, 7);

    private static TimeEntryBody Meeting(double? hours) => new("MEETING", null, Day, hours, null);

    [TestCase(0.25, "0.25")]
    [TestCase(0.245, "0.25")]
    [TestCase(1.005, "1.01")]
    [TestCase(0.30, "0.30")]
    [TestCase(24.0, "24.00")]
    [TestCase(24.004, "24.00")]
    public void Should_HoldTheHoursAtTwoPlacesHalfUp_When_TheyRoundIntoRange(double sent, string stored)
    {
        var (edit, _) = TimeEntryEdit.Validate(Meeting(sent));

        Assert.That(edit?.Hours.ToString(System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(stored));
    }

    [TestCase(0.244)]
    [TestCase(0.0)]
    [TestCase(-1.0)]
    [TestCase(24.005)]
    [TestCase(26.0)]
    [TestCase(1e300)]
    [TestCase(-1e300)]
    [TestCase(double.NaN)]
    [TestCase(double.PositiveInfinity)]
    public void Should_RefuseTheHours_When_TheyFallOutsideAQuarterHourToADay(double sent)
    {
        var (_, refusal) = TimeEntryEdit.Validate(Meeting(sent));

        Assert.That(
            refusal,
            Is.EqualTo((
                "hours",
                "Between 0.25 and 24 hours. A quarter of an hour is the smallest unit this product records, and a day is the "
                + "largest.")));
    }

    [TestCase(null, null, true, 1.0, "subjectType")]
    [TestCase("MEETING", null, false, 1.0, "spentOn")]
    [TestCase("ISSUE", null, true, 1.0, "issueKey")]
    [TestCase("ISSUE", "   ", true, 1.0, "issueKey")]
    [TestCase("LEAVE", "AB-1", true, 1.0, "issueKey")]
    [TestCase("LEAVE", null, true, null, "hours")]
    public void Should_FileTheRefusalUnderItsField_When_TheBodyIsWrong(
        string? subjectType, string? issueKey, bool dated, double? hours, string field)
    {
        var (edit, refusal) = TimeEntryEdit.Validate(
            new TimeEntryBody(subjectType, issueKey, dated ? Day : null, hours, null));

        Assert.Multiple(() =>
        {
            Assert.That(edit, Is.Null);
            Assert.That(refusal?.Field, Is.EqualTo(field));
        });
    }

    [Test]
    public void Should_StripTheKeyAndTheNote_When_AnIssueEntryIsValid()
    {
        var (edit, refusal) = TimeEntryEdit.Validate(new TimeEntryBody("ISSUE", " AB-1 ", Day, 2, "  card form "));

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.Null);
            Assert.That(edit, Is.EqualTo(new TimeEntryEdit(TimeSubjectType.ISSUE, "AB-1", Day, 2.00m, "card form")));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void Should_StoreNoNote_When_TheNoteIsBlank(string? note)
    {
        var (edit, _) = TimeEntryEdit.Validate(new TimeEntryBody("INTERNAL", "", Day, 2, note));

        Assert.That(edit?.Note, Is.Null);
    }

    [TestCase(null, true)]
    [TestCase("ISSUE", true)]
    [TestCase("TRAINING", true)]
    [TestCase("TEST_RUN", false)]
    [TestCase("meeting", false)]
    [TestCase("1", false)]
    [TestCase("", false)]
    public void Should_ReadTheSubjectTypeAsTheContractSpellsIt_When_ItIsSent(string? subjectType, bool readable) =>
        Assert.That(
            new TimeEntryBody(subjectType, null, Day, 1, null).HasReadableSubjectType(), Is.EqualTo(readable));
}
