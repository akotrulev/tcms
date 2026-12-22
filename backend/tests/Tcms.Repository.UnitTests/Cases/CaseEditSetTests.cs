using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Cases;

/// <summary>
/// The three collections of <see cref="CaseEdit"/> a version hashes — classification, the two condition lists and the declines — and the
/// rule common to all: absent is "leave it alone" and is not validated, empty clears.
/// </summary>
[TestFixture]
public sealed class CaseEditSetTests
{
    private static readonly Guid Dimension = Guid.Parse("0193f000-0000-7000-8000-0000000d1001");
    private static readonly Guid Priorities = Guid.Parse("0193f000-0000-7000-8000-0000000d1002");
    private static readonly Guid ValueA = Guid.Parse("0193f000-0000-7000-8000-0000000a0001");
    private static readonly Guid ValueB = Guid.Parse("0193f000-0000-7000-8000-0000000a0002");
    private static readonly Guid Loose = Guid.Parse("0193f000-0000-7000-8000-0000000a0003");
    private static readonly Guid Unknown = Guid.Parse("0193f000-0000-7000-8000-0000000a00ff");
    private static readonly Guid Login = Guid.Parse("0193f000-0000-7000-8000-0000000c0001");
    private static readonly Guid Cleanup = Guid.Parse("0193f000-0000-7000-8000-0000000c0002");
    private static readonly Guid Attachment = Guid.Parse("0193f000-0000-7000-8000-0000000e0001");
    private static readonly Guid Invisible = Guid.Parse("0193f000-0000-7000-8000-0000000e0002");

    private static ClassificationVocabulary Vocabulary() =>
        ClassificationVocabulary.Of(
        [
            new ClassificationDimension(ClassificationDimensionAppliesTo.CASE, ClassificationDimensionCardinality.SINGLE, false, Dimension, "test-type", false, "Test Type", [Value(ValueA), Value(ValueB)]),
            new ClassificationDimension(ClassificationDimensionAppliesTo.BOTH, ClassificationDimensionCardinality.MULTI, false, Priorities, "area", false, "Area", [Value(Loose)]),
        ]);

    private static ClassificationValue Value(Guid id) => new(null, id, "value", null, "value");

    private static CaseEditContext Offering() => Context() with { Vocabulary = Vocabulary() };

    [Test]
    public void Should_RefuseAValueTheProjectDoesNotOffer_When_ItIsRetiredForeignOrUnknown() =>
        Assert.That(
            ErrorsOf(Request() with { ClassificationValueIds = [Unknown] }, Offering())["classificationValueIds"],
            Is.EqualTo(new[] { "That value is not one this project offers." }));

    [Test]
    public void Should_RefuseASecondValueOnASingleAxis_When_TwoDifferentOnesAreChosen() =>
        Assert.That(
            ErrorsOf(Request() with { ClassificationValueIds = [ValueA, ValueB] }, Offering())["classificationValueIds"],
            Is.EqualTo(new[] { "Choose one Test Type, not several." }));

    [Test]
    public void Should_AcceptSeveralValuesOnAMultiAxisAndOneOnASingle_When_Chosen() =>
        Assert.That(ErrorsOf(Request() with { ClassificationValueIds = [ValueA, Loose] }, Offering()), Is.Empty);

    [Test]
    public void Should_CollapseARepeatedValue_When_TheSameIdIsSentTwice() =>
        Assert.That(ValidOf(Request() with { ClassificationValueIds = [ValueA, ValueA, null] }, Offering()).Edit.ClassificationValueIds, Is.EqualTo(new[] { ValueA }));

    [Test]
    public void Should_HashTwoOrdersAlike_When_TheSameValuesAreChosenInADifferentOrder()
    {
        var forwards = ValidOf(Request() with { ClassificationValueIds = [Loose, ValueA] }, Offering()).Edit;
        var backwards = ValidOf(Request() with { ClassificationValueIds = [ValueA, Loose] }, Offering()).Edit;

        Assert.That(CaseVersions.Hash(forwards), Is.EqualTo(CaseVersions.Hash(backwards)));
    }

    [Test]
    public void Should_TakeTheStoredSetUnvalidated_When_TheFieldIsAbsent() =>
        Assert.That(
            ValidOf(Request(), Context() with { StoredClassificationValueIds = new HashSet<Guid> { Unknown } }).Edit.ClassificationValueIds,
            Is.EqualTo(new[] { Unknown }));

    [Test]
    public void Should_ClearTheClassification_When_TheListIsEmpty() =>
        Assert.That(
            ValidOf(Request() with { ClassificationValueIds = [] }, Context() with { StoredClassificationValueIds = new HashSet<Guid> { ValueA } }).Edit.ClassificationValueIds,
            Is.Empty);

    [Test]
    public void Should_RefuseAnInlineCondition_When_NothingCouldRenderIt() =>
        Assert.That(
            ErrorsOf(Request() with { Postconditions = [new Tcms.Repository.Suites.ConditionRefBody(null, ["Clean up"])] })["postconditions"],
            Is.EqualTo(new[] { "Attach a condition from the library. Inline conditions are not supported yet." }));

    [Test]
    public void Should_AskForACondition_When_TheEntryNamesNone() =>
        Assert.That(
            ErrorsOf(Request() with { Preconditions = [new Tcms.Repository.Suites.ConditionRefBody(null, null)] })["preconditions"],
            Is.EqualTo(new[] { "Choose a condition." }));

    [Test]
    public void Should_RefuseAConditionTheProjectDoesNotOffer_When_ItIsNotAcceptable() =>
        Assert.That(
            ErrorsOf(Request() with { Preconditions = [Condition(Login)] })["preconditions"],
            Is.EqualTo(new[] { "That condition is not one this project offers." }));

    [Test]
    public void Should_KeepTheOrderAndCollapseDuplicates_When_AListNamesAcceptableConditions()
    {
        var context = Context() with { AcceptableConditionIds = new HashSet<Guid> { Login, Cleanup } };

        Assert.That(
            ValidOf(Request() with { Preconditions = [Condition(Cleanup), Condition(Login), Condition(Cleanup), null], Postconditions = [Condition(Cleanup)] }, context).Edit.PreconditionIds,
            Is.EqualTo(new[] { Cleanup, Login }));
    }

    [Test]
    public void Should_TakeTheStoredListUnvalidated_When_AConditionListIsAbsent() =>
        Assert.That(
            ValidOf(Request(), Context() with { StoredPreconditionIds = [Login], StoredPostconditionIds = [Cleanup] }).Edit.PostconditionIds,
            Is.EqualTo(new[] { Cleanup }));

    [Test]
    public void Should_DetachEverything_When_AConditionListIsEmpty() =>
        Assert.That(
            ValidOf(Request() with { Preconditions = [] }, Context() with { StoredPreconditionIds = [Login] }).Edit.PreconditionIds,
            Is.Empty);

    [Test]
    public void Should_RefuseADeclineTheCaseDoesNotInherit_When_ItIsNotDeclinable() =>
        Assert.That(
            ErrorsOf(Request() with { DeclinedConditionIds = [Attachment] })["declinedConditionIds"],
            Is.EqualTo(new[] { "That condition is not one this case inherits." }));

    [Test]
    public void Should_AddBackTheInvisibleDeclines_When_AStoredDeclineWasNeverOffered()
    {
        var context = Context() with
        {
            DeclinableAttachmentIds = new HashSet<Guid> { Attachment },
            RetainedAttachmentIds = new HashSet<Guid> { Attachment, Invisible },
            StoredDeclinedIds = [Invisible],
        };

        Assert.That(
            ValidOf(Request() with { DeclinedConditionIds = [Attachment] }, context).Edit.DeclinedConditionIds.Order(JavaUuidOrder.Instance),
            Is.EqualTo(new[] { Attachment, Invisible }.Order(JavaUuidOrder.Instance)));
    }

    [Test]
    public void Should_DropADeclineTheFolderNoLongerImposes_When_TheCaseMoves()
    {
        var context = Context() with
        {
            DeclinableAttachmentIds = new HashSet<Guid> { Attachment },
            RetainedAttachmentIds = new HashSet<Guid>(),
        };

        Assert.That(ValidOf(Request() with { DeclinedConditionIds = [Attachment] }, context).Edit.DeclinedConditionIds, Is.Empty);
    }

    [Test]
    public void Should_KeepTheStoredDeclinesWithinTheBound_When_TheFieldIsAbsent()
    {
        var context = Context() with
        {
            RetainedAttachmentIds = new HashSet<Guid> { Attachment },
            StoredDeclinedIds = [Attachment, Attachment, Invisible],
        };

        Assert.That(ValidOf(Request(), context).Edit.DeclinedConditionIds, Is.EqualTo(new[] { Attachment }));
    }

    [Test]
    public void Should_ReferenceEveryConditionNamedInEitherList_When_TheLibraryHalfIsResolved() =>
        Assert.That(
            CaseEdit.ReferencedConditionIds([Condition(Login), null], [new Tcms.Repository.Suites.ConditionRefBody(null, ["x"]), Condition(Cleanup)]),
            Is.EquivalentTo(new[] { Login, Cleanup }));

    [Test]
    public void Should_ReferenceNothing_When_NeitherListIsSent() =>
        Assert.That(CaseEdit.ReferencedConditionIds(null, null), Is.Empty);
}
