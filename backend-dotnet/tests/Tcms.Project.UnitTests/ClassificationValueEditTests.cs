using Tcms.Project.Persistence;

namespace Tcms.Project.UnitTests;

/// <summary>The Java <c>ClassificationValueEdit</c>: names unique among live siblings without case, parents on the same axis.</summary>
[TestFixture]
public sealed class ClassificationValueEditTests
{
    private static readonly Guid Feature = TestIds.Next();
    private static readonly Guid TestType = TestIds.Next();
    private static readonly ClassificationValue Payments = ClassificationValue.Create(TestIds.Next(), Guid.Empty, Feature, null, null, "Payments", null, 0);
    private static readonly ClassificationValue Refunds = ClassificationValue.Create(
        TestIds.Next(), Guid.Empty, Feature, Payments.Id, Payments.Path.ToString(), "Refunds", null, 0);
    private static readonly ClassificationValue Functional = ClassificationValue.Create(TestIds.Next(), Guid.Empty, TestType, null, null, "Functional", null, 0);
    private static readonly ClassificationValue[] Live = [Payments, Refunds, Functional];

    private static IReadOnlyCollection<string> ErrorFields(ClassificationValueEdit.Outcome outcome) =>
        outcome is ClassificationValueEdit.Outcome.Invalid invalid ? invalid.Errors.Keys.ToArray() : [];

    [Test]
    public void Should_AcceptAChild_When_TheParentIsOnTheSameAxis()
    {
        var outcome = ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, " Chargebacks ", Payments.Id, " #b7791f "), Feature, Live);

        Assert.That(outcome, Is.EqualTo(new ClassificationValueEdit.Outcome.Valid(new ClassificationValueEdit("Chargebacks", Payments.Id, "#b7791f"))));
    }

    [Test]
    public void Should_RefuseTheParent_When_ItIsOnAnotherAxis()
    {
        var outcome = ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, "Ledger", Functional.Id, null), Feature, Live);

        Assert.That(ErrorFields(outcome), Is.EqualTo(new[] { "parentId" }));
    }

    [Test]
    public void Should_RefuseTheNameWithoutCase_When_ASiblingHoldsIt()
    {
        var outcome = ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, "pAyMeNtS", null, null), Feature, Live);

        Assert.That(ErrorFields(outcome), Is.EqualTo(new[] { "name" }));
    }

    [Test]
    public void Should_AllowTheName_When_ItRepeatsUnderAnotherParent()
    {
        var outcome = ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, "Refunds", null, null), Feature, Live);

        Assert.That(outcome, Is.InstanceOf<ClassificationValueEdit.Outcome.Valid>());
    }

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_FileTheName_When_ItIsBlank(string? name) =>
        Assert.That(ErrorFields(ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, name, null, null), Feature, Live)), Is.EqualTo(new[] { "name" }));

    [Test]
    public void Should_FileTheNameAndTheColour_When_BothAreWrong()
    {
        var outcome = ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, new string('x', 151), null, "red"), Feature, Live);

        Assert.That(ErrorFields(outcome), Is.EqualTo(new[] { "name", "color" }));
    }

    [Test]
    public void Should_RefuseTheColour_When_ItEndsInANewline() =>
        Assert.That(
            ErrorFields(ClassificationValueEdit.ValidateCreate(new ClassificationValueBody(Feature, "Tinted", null, "#b7791f\nx"), Feature, Live)),
            Is.EqualTo(new[] { "color" }));

    [Test]
    public void Should_KeepItsOwnName_When_AValueIsEditedUnchanged()
    {
        var outcome = ClassificationValueEdit.ValidateEdit(new ClassificationValueBody(null, "Payments", null, null), Payments, Live);

        Assert.That(outcome, Is.EqualTo(new ClassificationValueEdit.Outcome.Valid(new ClassificationValueEdit("Payments", null, null))));
    }

    [Test]
    public void Should_RefuseAMoveAndARedimension_When_TheEditNamesBoth()
    {
        var outcome = ClassificationValueEdit.ValidateEdit(new ClassificationValueBody(TestType, "Refunds", TestIds.Next(), null), Refunds, Live);

        Assert.That(ErrorFields(outcome), Is.EqualTo(new[] { "parentId", "dimensionId" }));
    }

    [Test]
    public void Should_AcceptTheSameParentAndDimension_When_TheEditRepeatsThem()
    {
        var outcome = ClassificationValueEdit.ValidateEdit(new ClassificationValueBody(Feature, "Returns", Payments.Id, null), Refunds, Live);

        Assert.That(outcome, Is.InstanceOf<ClassificationValueEdit.Outcome.Valid>());
    }

    [Test]
    public void Should_RefuseARename_When_ASiblingHoldsTheName()
    {
        var sibling = ClassificationValue.Create(TestIds.Next(), Guid.Empty, Feature, null, null, "Cards", null, 1);

        var outcome = ClassificationValueEdit.ValidateEdit(new ClassificationValueBody(null, "cards", null, null), Payments, [.. Live, sibling]);

        Assert.That(ErrorFields(outcome), Is.EqualTo(new[] { "name" }));
    }
}
