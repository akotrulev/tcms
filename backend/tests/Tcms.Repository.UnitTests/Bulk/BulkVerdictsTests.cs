using Tcms.Http.Contract;
using Tcms.Repository.Bulk;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;

namespace Tcms.Repository.UnitTests.Bulk;

/// <summary>
/// The per-case rules: every <see cref="BulkCommand"/> against every <see cref="BulkVerdict"/> it can reach. A preview and a commit call the same
/// function, so what is proven here is what both report.
/// </summary>
[TestFixture]
public sealed class BulkVerdictsTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000d101");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000d102");
    private static readonly Guid Actor = Guid.Parse("0193f000-0000-7000-8000-00000000d103");
    private static readonly Guid CaseId = Guid.Parse("0193f000-0000-7000-8000-00000000d104");
    private static readonly Guid OtherSuite = Guid.Parse("0193f000-0000-7000-8000-00000000d105");
    private static readonly Guid ConditionId = Guid.Parse("0193f000-0000-7000-8000-00000000d106");
    private static readonly Guid OtherCondition = Guid.Parse("0193f000-0000-7000-8000-00000000d107");
    private static readonly Guid Owner = Guid.Parse("0193f000-0000-7000-8000-00000000d108");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static TestCaseRow Row(string status = "DRAFT", AutomationStatus automation = AutomationStatus.MANUAL)
    {
        var row = TestCaseRow.Create(CaseId, Company, Project, "TC-1", 1, ValidOf(Request() with { AutomationStatus = automation, AutomationKey = automation == AutomationStatus.AUTOMATED ? "k" : null }).Edit, Actor, null, Now);
        if (status != "DRAFT")
        {
            row.MoveToStatus(status, Actor, Now);
        }

        return row;
    }

    private static BulkContext Context(CaseEdit? reconstructed = null) =>
        new(
            [],
            new HashSet<Guid>(),
            [],
            [],
            [],
            [],
            new HashSet<Guid>(),
            new Dictionary<Guid, IReadOnlySet<Guid>>(),
            reconstructed is null ? new Dictionary<Guid, CaseEdit>() : new Dictionary<Guid, CaseEdit> { [CaseId] = reconstructed },
            new Dictionary<Guid, string>());

    private static BulkContext Reconstructable() => Context(ValidOf(Request()).Edit);

    private static BulkVerdict Evaluate(TestCaseRow row, BulkCommand command, BulkContext context, bool approver = false) =>
        BulkVerdicts.Evaluate(row, command, context, approver);

    [Test]
    public void Should_BeUnchanged_When_TheCaseAlreadyHasTheStatus() =>
        Assert.That(Evaluate(Row("APPROVED"), new BulkCommand.SetStatus(LifecycleStatus.APPROVED), Context()), Is.EqualTo(new BulkVerdict.Unchanged()));

    [Test]
    public void Should_Move_When_TheLadderHasTheEdgeAndTheCallerMayTakeIt() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetStatus(LifecycleStatus.IN_REVIEW), Context()), Is.EqualTo(new BulkVerdict.Changed()));

    [Test]
    public void Should_SkipWithTheLaddersSentence_When_ADraftIsApprovedDirectly() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetStatus(LifecycleStatus.APPROVED), Context(), approver: true),
            Is.EqualTo(new BulkVerdict.Skipped("A case is approved after it has been reviewed. Submit it for review first.")));

    [Test]
    public void Should_SkipTheApprovalAndNameTheLead_When_ACallerWithoutApproveTakesACaseToApproved() =>
        Assert.That(Evaluate(Row("IN_REVIEW"), new BulkCommand.SetStatus(LifecycleStatus.APPROVED), Context()),
            Is.EqualTo(new BulkVerdict.Skipped("Only a test lead can approve cases. Submit them for review instead.")));

    [TestCase(LifecycleStatus.DRAFT)]
    [TestCase(LifecycleStatus.IN_REVIEW)]
    [TestCase(LifecycleStatus.DEPRECATED)]
    public void Should_SkipNamingTheStateTheRowIsIn_When_ACallerWithoutApproveLeavesAnApproval(LifecycleStatus target) =>
        Assert.That(Evaluate(Row("APPROVED"), new BulkCommand.SetStatus(target), Context()),
            Is.EqualTo(new BulkVerdict.Skipped("Only a test lead can change a case that is already approved.")));

    [Test]
    public void Should_MoveAnApprovedRowOut_When_TheCallerHoldsApprove() =>
        Assert.That(Evaluate(Row("APPROVED"), new BulkCommand.SetStatus(LifecycleStatus.DRAFT), Context(), approver: true), Is.EqualTo(new BulkVerdict.Changed()));

    [Test]
    public void Should_SkipWithThePoliciesSentence_When_TheReviewPolicyRefusesTheApproval()
    {
        var context = Context() with { ReviewRefusals = new Dictionary<Guid, string> { [CaseId] = "Your own work needs a second reviewer." } };

        Assert.That(Evaluate(Row("IN_REVIEW"), new BulkCommand.SetStatus(LifecycleStatus.APPROVED), context, approver: true),
            Is.EqualTo(new BulkVerdict.Skipped("Your own work needs a second reviewer.")));
    }

    [TestCase("APPROVED", "approved")]
    [TestCase("DRAFT", "draft")]
    [TestCase("IN_REVIEW", "in review")]
    [TestCase("DEPRECATED", "deprecated")]
    public void Should_SpellTheCurrentStatusLowerCase_When_TheLeadOnlySentenceNamesIt(string current, string spelled) =>
        Assert.That(
            BulkVerdicts.LeadOnly(Enum.Parse<LifecycleStatus>(current), LifecycleStatus.DRAFT),
            Is.EqualTo($"Only a test lead can change a case that is already {spelled}."));

    [Test]
    public void Should_RefuseAStatusTheEnumDoesNotList_When_TheLeadOnlySentenceIsAsked() =>
        Assert.That(() => BulkVerdicts.LeadOnly((LifecycleStatus)99, LifecycleStatus.DRAFT), Throws.InstanceOf<ArgumentOutOfRangeException>());

    [Test]
    public void Should_BeUnchanged_When_TheAutomationStatusAndReasonAreTheSame() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetAutomationStatus(AutomationStatus.MANUAL, null), Context()), Is.EqualTo(new BulkVerdict.Unchanged()));

    [Test]
    public void Should_Change_When_TheStatusDiffersAndTheStoredCaseReconstructs() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetAutomationStatus(AutomationStatus.TO_BE_AUTOMATED, null), Reconstructable()), Is.EqualTo(new BulkVerdict.Changed()));

    [Test]
    public void Should_SkipAskingForASave_When_TheStatusDiffersAndTheStoredCaseDoesNotReconstruct() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetAutomationStatus(AutomationStatus.TO_BE_AUTOMATED, null), Context()), Is.EqualTo(new BulkVerdict.Skipped(BulkVerdicts.NeedsASave)));

    [Test]
    public void Should_NotCallItUnchanged_When_OnlyTheReasonDiffers() =>
        Assert.That(Evaluate(Row(), new BulkCommand.SetAutomationStatus(AutomationStatus.MANUAL, "why"), Reconstructable()), Is.EqualTo(new BulkVerdict.Changed()));

    [Test]
    public void Should_CompareOwnersIncludingNone()
    {
        var owned = Row();
        owned.AssignOwner(Owner, Actor, Now);

        Assert.Multiple(() =>
        {
            Assert.That(Evaluate(owned, new BulkCommand.SetOwner(Owner), Context()), Is.EqualTo(new BulkVerdict.Unchanged()));
            Assert.That(Evaluate(owned, new BulkCommand.SetOwner(null), Context()), Is.EqualTo(new BulkVerdict.Changed()));
            Assert.That(Evaluate(Row(), new BulkCommand.SetOwner(Owner), Context()), Is.EqualTo(new BulkVerdict.Changed()), "the creator owns a new case, so the fixture's owner differs");
        });
    }

    [Test]
    public void Should_BeUnchanged_When_TheCaseIsAlreadyInTheTargetSuite() =>
        Assert.That(Evaluate(Row(), new BulkCommand.MoveToSuite(Cases.CaseEditFixtures.Suite), Context()), Is.EqualTo(new BulkVerdict.Unchanged()));

    [Test]
    public void Should_Move_When_TheTargetDiffersAndTheStoredCaseReconstructs() =>
        Assert.That(Evaluate(Row(), new BulkCommand.MoveToSuite(OtherSuite), Reconstructable()), Is.EqualTo(new BulkVerdict.Changed()));

    [Test]
    public void Should_SkipAskingForASave_When_TheCaseCannotBeVersioned() =>
        Assert.That(Evaluate(Row(), new BulkCommand.MoveToSuite(OtherSuite), Context()), Is.EqualTo(new BulkVerdict.Skipped(BulkVerdicts.NeedsASave)));

    [Test]
    public void Should_TreatTagsAsASet_When_TheyAreAdded()
    {
        var carrying = Context();
        carrying.Tags[CaseId] = ["payments", "regression", "extra"];

        Assert.Multiple(() =>
        {
            Assert.That(Evaluate(Row(), new BulkCommand.AddTags(["payments", "regression"]), carrying), Is.EqualTo(new BulkVerdict.Unchanged()));
            Assert.That(Evaluate(Row(), new BulkCommand.AddTags(["payments", "new"]), carrying), Is.EqualTo(new BulkVerdict.Changed()));
            Assert.That(Evaluate(Row(), new BulkCommand.AddTags(["payments"]), Context()), Is.EqualTo(new BulkVerdict.Changed()), "a case with no tags at all");
        });
    }

    [Test]
    public void Should_AttachOnce_When_TheSameConditionOfTheSameKindIsAlreadyThere()
    {
        var context = Context();
        context.Conditions[CaseId] = [CaseCondition.Of(Actor, Company, CaseId, ConditionId, "PRE", 0)];

        Assert.Multiple(() =>
        {
            Assert.That(Evaluate(Row(), new BulkCommand.AttachCondition(ConditionId, "PRE"), context), Is.EqualTo(new BulkVerdict.Unchanged()));
            Assert.That(Evaluate(Row(), new BulkCommand.AttachCondition(ConditionId, "POST"), context), Is.EqualTo(new BulkVerdict.Changed()), "the other list is another attachment");
            Assert.That(Evaluate(Row(), new BulkCommand.AttachCondition(OtherCondition, "PRE"), context), Is.EqualTo(new BulkVerdict.Changed()));
            Assert.That(Evaluate(Row(), new BulkCommand.AttachCondition(ConditionId, "PRE"), Context()), Is.EqualTo(new BulkVerdict.Changed()));
        });
    }

    [Test]
    public void Should_DetachFromEitherList_When_TheCaseCarriesTheCondition()
    {
        var context = Context();
        context.Conditions[CaseId] = [CaseCondition.Of(Actor, Company, CaseId, ConditionId, "POST", 0)];

        Assert.Multiple(() =>
        {
            Assert.That(Evaluate(Row(), new BulkCommand.DetachCondition(ConditionId), context), Is.EqualTo(new BulkVerdict.Changed()));
            Assert.That(Evaluate(Row(), new BulkCommand.DetachCondition(OtherCondition), context), Is.EqualTo(new BulkVerdict.Unchanged()));
            Assert.That(Evaluate(Row(), new BulkCommand.DetachCondition(ConditionId), Context()), Is.EqualTo(new BulkVerdict.Unchanged()));
        });
    }

    [Test]
    public void Should_NameEachVerdictAsTheJavaVariantDid()
    {
        Assert.That(
            new BulkVerdict[] { new BulkVerdict.Changed(), new BulkVerdict.Unchanged(), new BulkVerdict.Skipped("x") }.Select(verdict => verdict.Name),
            Is.EqualTo(new[] { "Changed", "Unchanged", "Skipped" }), "tcms.repository.bulk.items tags these as its verdict");
    }

    [Test]
    public void Should_HaveExactlyThreeVerdictVariants() =>
        Assert.That(typeof(BulkVerdict).GetNestedTypes().Where(type => type.IsSubclassOf(typeof(BulkVerdict))).Select(type => type.Name), Is.EquivalentTo(new[] { "Changed", "Unchanged", "Skipped" }));

    [Test]
    public void Should_AnswerEveryCommandAVerdict_When_ItIsEvaluatedAgainstARow()
    {
        var commands = new BulkCommand[]
        {
            new BulkCommand.SetStatus(LifecycleStatus.IN_REVIEW),
            new BulkCommand.SetAutomationStatus(AutomationStatus.TO_BE_AUTOMATED, null),
            new BulkCommand.SetOwner(Owner),
            new BulkCommand.MoveToSuite(OtherSuite),
            new BulkCommand.AddTags(["x"]),
            new BulkCommand.AttachCondition(ConditionId, "PRE"),
            new BulkCommand.DetachCondition(ConditionId),
        };

        Assert.That(commands.Select(command => Evaluate(Row(), command, Reconstructable())), Has.All.InstanceOf<BulkVerdict>());
        Assert.That(
            typeof(BulkCommand).GetNestedTypes().Count(type => type.IsSubclassOf(typeof(BulkCommand))), Is.EqualTo(commands.Length), "a variant added to the family needs a rule in BulkVerdicts.Evaluate and a line here");
    }
}
