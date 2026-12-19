using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>Ports the Java <c>DroppedFieldsTest</c>: the sentence each row will still be showing a year from now.</summary>
[TestFixture]
public sealed class DroppedFieldsTests
{
    private const string Kept =
        "releases replace sprints (D6); each sprint was kept as a label, which carries no dates, capacity or board";

    private static SourceProjectSnapshot SnapshotOf(params SourceField[] fields) => new([], [], [], [], [], fields, 0);

    private static SourceField Picker(string name) => new(name, "picker", false, 1204);

    [Test]
    public void Should_SayTheSprintWasKept_When_EitherSourcesSprintFieldIsLabelled()
    {
        var rows = DroppedFields.Of(SnapshotOf(Picker("Sprint"), Picker("Iteration Path")), labelPerSprint: true);

        Assert.That(rows.Select(row => (row.Name, row.Reason)), Is.EqualTo(new[] { ("Sprint", Kept), ("Iteration Path", Kept) }));
    }

    [Test]
    public void Should_KeepTheRowAndSayNothingWasKept_When_TheOptionIsOff()
    {
        var rows = DroppedFields.Of(SnapshotOf(Picker("Sprint"), Picker("Iteration Path")), labelPerSprint: false);

        const string Nothing = "releases replace sprints (D6); this run kept nothing in their place";

        Assert.That(rows.Select(row => row.Reason), Is.EqualTo(new[] { Nothing, Nothing }));
    }

    [Test]
    public void Should_NameACustomFieldAsOne_When_TheOptionDoesNotTouchIt()
    {
        var row = DroppedFields.Of(SnapshotOf(new SourceField("Squad", "picker", true, 137)), labelPerSprint: true).Single();

        Assert.Multiple(() =>
        {
            Assert.That(row.Name, Is.EqualTo("Custom: \"Squad\""));
            Assert.That(row.Reason, Is.EqualTo("no custom fields in this product"));
            Assert.That((row.FieldType, row.ValueCount), Is.EqualTo(("picker", 137)));
        });
    }

    [TestCase("Story point estimate", "estimates here are hours; points have no conversion")]
    [TestCase("FLAGGED", "use a label or the Blocked status")]
    [TestCase("Severity", "no equivalent in this product")]
    public void Should_AnswerByNameInAnyCase_When_ABuiltInIsDropped(string name, string reason) =>
        Assert.That(DroppedFields.Of(SnapshotOf(Picker(name)), labelPerSprint: false).Single().Reason, Is.EqualTo(reason));
}
