using Tcms.Http.Contract;
using Tcms.Repository.Bulk;

namespace Tcms.Repository.UnitTests.Bulk;

/// <summary>
/// Every <see cref="BulkCommand"/> variant, once: whether it changes authored content, and what it writes to the audit row. C# has no
/// exhaustive switch over an open abstract type, so the guard against a variant nobody proved is the reflection test below: a new subtype with no row
/// in <see cref="Variants"/> fails it, which is the compile error the Java sealed interface gave (plan 027 D27).
/// </summary>
[TestFixture]
public sealed class BulkCommandTests
{
    private static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000d011");
    private static readonly Guid Condition = Guid.Parse("0193f000-0000-7000-8000-00000000d012");
    private static readonly Guid Owner = Guid.Parse("0193f000-0000-7000-8000-00000000d013");

    public static IEnumerable<TestCaseData> Variants()
    {
        yield return Row(new BulkCommand.SetStatus(LifecycleStatus.IN_REVIEW), false, "case.bulk.status_changed", """{"changed":3,"lifecycleStatus":"IN_REVIEW"}""");
        yield return Row(new BulkCommand.SetStatus(LifecycleStatus.APPROVED), false, "case.bulk.approved", """{"changed":3,"lifecycleStatus":"APPROVED"}""");
        yield return Row(new BulkCommand.SetAutomationStatus(AutomationStatus.NOT_AUTOMATABLE, "a reason"), true, "case.bulk.automation_status_changed", """{"changed":3,"automationStatus":"NOT_AUTOMATABLE"}""");
        yield return Row(new BulkCommand.SetOwner(Owner), false, "case.bulk.owner_changed", $$"""{"changed":3,"ownerId":"{{Owner}}"}""");
        yield return Row(new BulkCommand.SetOwner(null), false, "case.bulk.owner_changed", """{"changed":3,"ownerId":null}""");
        yield return Row(new BulkCommand.MoveToSuite(Suite), true, "case.bulk.moved", $$"""{"changed":3,"suiteId":"{{Suite}}"}""");
        yield return Row(new BulkCommand.AddTags(["a", "b"]), false, "case.bulk.tagged", """{"changed":3,"tagCount":2}""");
        yield return Row(new BulkCommand.AttachCondition(Condition, "POST"), false, "case.bulk.condition_attached", $$"""{"changed":3,"conditionId":"{{Condition}}","kind":"POST"}""");
        yield return Row(new BulkCommand.DetachCondition(Condition), false, "case.bulk.condition_detached", $$"""{"changed":3,"conditionId":"{{Condition}}"}""");
    }

    private static TestCaseData Row(BulkCommand command, bool authored, string action, string detail) =>
        new(command, authored, action, detail) { TestName = $"Should_DescribeItself_When_{command.GetType().Name}_{command}" };

    [TestCaseSource(nameof(Variants))]
    public void Should_DescribeItself_When_AskedWhatItChangesAndWhatItWrites(
        object variant, bool authored, string action, string detail)
    {
        var command = (BulkCommand)variant;
        Assert.Multiple(() =>
        {
            Assert.That(command.ChangesAuthoredContent, Is.EqualTo(authored));
            Assert.That(command.AuditAction, Is.EqualTo(action));
            Assert.That(command.AuditDetail(3), Is.EqualTo(detail));
        });
    }

    [Test]
    public void Should_HaveARowForEveryVariant_When_ABulkCommandIsAdded()
    {
        var declared = typeof(BulkCommand).GetNestedTypes().Where(type => type.IsSubclassOf(typeof(BulkCommand))).ToList();
        var proven = Variants().Select(row => row.Arguments[0]!.GetType()).Distinct().ToList();

        Assert.Multiple(() =>
        {
            Assert.That(declared, Has.Count.EqualTo(7), "the seven the Java sealed interface lists");
            Assert.That(proven, Is.EquivalentTo(declared), "a variant with no row here has never been asked what it writes");
            Assert.That(declared, Has.All.Property("IsSealed").True, "a subtype another assembly could extend would not be a closed family");
        });
    }

    [Test]
    public void Should_ChangeAuthoredContentOnlyWhereTheVersionHashCoversTheField()
    {
        var authored = Variants().Select(row => (BulkCommand)row.Arguments[0]!).Where(command => command.ChangesAuthoredContent).Select(command => command.GetType()).Distinct();

        Assert.That(authored, Is.EquivalentTo(new[] { typeof(BulkCommand.MoveToSuite), typeof(BulkCommand.SetAutomationStatus) }), "CaseEdit carries the suite and the automation status, and nothing else a bulk action changes");
    }
}
