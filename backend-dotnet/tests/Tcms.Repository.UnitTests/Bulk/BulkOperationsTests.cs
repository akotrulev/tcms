using Tcms.Http.Contract;
using Tcms.Repository.Bulk;

namespace Tcms.Repository.UnitTests.Bulk;

/// <summary>
/// The parse of a bulk request: one arm per action, every field error, and the selection's shape. Pure, so every 400 is proven here without a row read.
/// </summary>
[TestFixture]
public sealed class BulkOperationsTests
{
    private static readonly Guid CaseA = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly Guid CaseB = Guid.Parse("0193f000-0000-7000-8000-00000000d002");
    private static readonly Guid Suite = Guid.Parse("0193f000-0000-7000-8000-00000000d003");
    private static readonly Guid Condition = Guid.Parse("0193f000-0000-7000-8000-00000000d004");
    private static readonly Guid Owner = Guid.Parse("0193f000-0000-7000-8000-00000000d005");

    private static BulkOperationBody Operation(BulkOperationAction? action, BulkPayloadBody? payload = null, params Guid?[] caseIds) =>
        new(action, caseIds.Length == 0 ? [CaseA] : caseIds, false, payload);

    private static BulkPayloadBody Payload(
        LifecycleStatus? status = null,
        AutomationStatus? automation = null,
        string? reason = null,
        Guid? owner = null,
        Guid? suite = null,
        IReadOnlyList<string?>? tags = null,
        Guid? condition = null,
        BulkPayloadConditionKind? kind = null) =>
        new(status, automation, reason, owner, suite, tags, condition, kind);

    private static BulkOperations.Outcome.Valid ValidOf(BulkOperationBody request) =>
        BulkOperations.Parse(request) as BulkOperations.Outcome.Valid ?? throw new InvalidOperationException("The request was expected to parse.");

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> ErrorsOf(BulkOperationBody? request) =>
        (BulkOperations.Parse(request) as BulkOperations.Outcome.Invalid)?.Errors ?? throw new InvalidOperationException("The request was expected to be refused.");

    [Test]
    public void Should_AskForAnAction_When_TheRequestIsAbsentOrCarriesNone()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ErrorsOf(null).Keys, Is.EqualTo(new[] { "action" }));
            Assert.That(ErrorsOf(Operation(null)).Keys, Is.EqualTo(new[] { "action" }), "an absent action must not bind as the first enum member");
            Assert.That(ErrorsOf(Operation(null))["action"], Is.EqualTo(new[] { "Choose an operation." }));
        });
    }

    [Test]
    public void Should_BindSetStatusToItsTarget_When_ItCarriesOne() =>
        Assert.That(ValidOf(Operation(BulkOperationAction.SET_STATUS, Payload(status: LifecycleStatus.APPROVED))).Command, Is.EqualTo(new BulkCommand.SetStatus(LifecycleStatus.APPROVED)));

    [Test]
    public void Should_NameLifecycleStatus_When_SetStatusCarriesNone() =>
        Assert.That(ErrorsOf(Operation(BulkOperationAction.SET_STATUS))["lifecycleStatus"], Is.EqualTo(new[] { "Choose a status." }));

    [TestCase(null)]
    [TestCase(LifecycleStatus.IN_REVIEW)]
    public void Should_AliasSubmitForReviewToInReview_When_NoStatusOrTheSameOneIsSent(LifecycleStatus? sent) =>
        Assert.That(ValidOf(Operation(BulkOperationAction.SUBMIT_FOR_REVIEW, Payload(status: sent))).Command, Is.EqualTo(new BulkCommand.SetStatus(LifecycleStatus.IN_REVIEW)));

    [Test]
    public void Should_RefuseAContradictingStatus_When_SubmitForReviewCarriesApproved() =>
        Assert.That(ErrorsOf(Operation(BulkOperationAction.SUBMIT_FOR_REVIEW, Payload(status: LifecycleStatus.APPROVED)))["lifecycleStatus"],
            Is.EqualTo(new[] { "SUBMIT_FOR_REVIEW always moves cases to In review. Use SET_STATUS to choose a different status." }));

    [Test]
    public void Should_NameAutomationStatus_When_SetAutomationStatusCarriesNone() =>
        Assert.That(ErrorsOf(Operation(BulkOperationAction.SET_AUTOMATION_STATUS))["automationStatus"], Is.EqualTo(new[] { "Choose an automation status." }));

    [TestCase(null)]
    [TestCase("   ")]
    public void Should_NameTheReason_When_NotAutomatableComesWithoutOne(string? reason) =>
        Assert.That(ErrorsOf(Operation(BulkOperationAction.SET_AUTOMATION_STATUS, Payload(automation: AutomationStatus.NOT_AUTOMATABLE, reason: reason)))["notAutomatableReason"],
            Is.EqualTo(new[] { "Say why these cases cannot be automated." }));

    [Test]
    public void Should_KeepTheTrimmedReason_When_NotAutomatableCarriesOne() =>
        Assert.That(ValidOf(Operation(BulkOperationAction.SET_AUTOMATION_STATUS, Payload(automation: AutomationStatus.NOT_AUTOMATABLE, reason: "  Needs a card terminal "))).Command,
            Is.EqualTo(new BulkCommand.SetAutomationStatus(AutomationStatus.NOT_AUTOMATABLE, "Needs a card terminal")));

    [Test]
    public void Should_DropTheReason_When_TheStatusIsNotNotAutomatable() =>
        Assert.That(ValidOf(Operation(BulkOperationAction.SET_AUTOMATION_STATUS, Payload(automation: AutomationStatus.AUTOMATED, reason: "left over"))).Command,
            Is.EqualTo(new BulkCommand.SetAutomationStatus(AutomationStatus.AUTOMATED, null)), "a reason beside AUTOMATED would be a sentence explaining an impossibility nobody claims");

    [Test]
    public void Should_ReadANullOwnerAsTheUnassignAndNotAsMissing()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ValidOf(Operation(BulkOperationAction.SET_OWNER, Payload(owner: Owner))).Command, Is.EqualTo(new BulkCommand.SetOwner(Owner)));
            Assert.That(ValidOf(Operation(BulkOperationAction.SET_OWNER, Payload())).Command, Is.EqualTo(new BulkCommand.SetOwner(null)));
            Assert.That(ValidOf(Operation(BulkOperationAction.SET_OWNER)).Command, Is.EqualTo(new BulkCommand.SetOwner(null)), "an absent payload clears too");
        });
    }

    [Test]
    public void Should_BindMoveToSuite_When_ItCarriesASuite() =>
        Assert.That(ValidOf(Operation(BulkOperationAction.MOVE_TO_SUITE, Payload(suite: Suite))).Command, Is.EqualTo(new BulkCommand.MoveToSuite(Suite)));

    [Test]
    public void Should_NameSuiteId_When_MoveToSuiteCarriesNone() =>
        Assert.That(ErrorsOf(Operation(BulkOperationAction.MOVE_TO_SUITE))["suiteId"], Is.EqualTo(new[] { "Choose a suite to move these cases into." }));

    [Test]
    public void Should_TrimDropBlanksAndCollapseDuplicatesButKeepCaseAndOrder_When_TagsAreAdded()
    {
        var command = (BulkCommand.AddTags)ValidOf(Operation(BulkOperationAction.ADD_TAGS, Payload(tags: [" regression ", "", null, "Regression", "regression", "payments"]))).Command;

        Assert.That(command.Tags, Is.EqualTo(new[] { "regression", "Regression", "payments" }));
    }

    [TestCase(null)]
    public void Should_NameTags_When_NoTagIsSent(string? first)
    {
        Assert.Multiple(() =>
        {
            Assert.That(ErrorsOf(Operation(BulkOperationAction.ADD_TAGS))["tags"], Is.EqualTo(new[] { "Type at least one tag." }));
            Assert.That(ErrorsOf(Operation(BulkOperationAction.ADD_TAGS, Payload(tags: [first])))["tags"], Is.EqualTo(new[] { "Type at least one tag." }));
            Assert.That(ErrorsOf(Operation(BulkOperationAction.ADD_TAGS, Payload(tags: ["  ", string.Empty])))["tags"], Is.EqualTo(new[] { "Type at least one tag." }));
        });
    }

    [Test]
    public void Should_AttachAPreconditionByDefault_When_NoKindIsSent()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ValidOf(Operation(BulkOperationAction.ATTACH_CONDITIONS, Payload(condition: Condition))).Command, Is.EqualTo(new BulkCommand.AttachCondition(Condition, "PRE")));
            Assert.That(ValidOf(Operation(BulkOperationAction.ATTACH_CONDITIONS, Payload(condition: Condition, kind: BulkPayloadConditionKind.POST))).Command,
                Is.EqualTo(new BulkCommand.AttachCondition(Condition, "POST")));
        });
    }

    [TestCase(BulkOperationAction.ATTACH_CONDITIONS)]
    [TestCase(BulkOperationAction.DETACH_CONDITIONS)]
    public void Should_NameConditionId_When_ANoConditionIsChosen(BulkOperationAction action) =>
        Assert.That(ErrorsOf(Operation(action))["conditionId"], Is.EqualTo(new[] { "Choose a condition." }));

    [Test]
    public void Should_BindDetach_When_ItCarriesACondition() =>
        Assert.That(ValidOf(Operation(BulkOperationAction.DETACH_CONDITIONS, Payload(condition: Condition))).Command, Is.EqualTo(new BulkCommand.DetachCondition(Condition)));

    [Test]
    public void Should_RefuseAnEmptySelection_When_NoIdIsSent()
    {
        var empty = new BulkOperationBody(BulkOperationAction.SET_STATUS, [], false, Payload(status: LifecycleStatus.DRAFT));
        var nulls = empty with { CaseIds = [null, null] };
        var absent = empty with { CaseIds = null };

        Assert.Multiple(() =>
        {
            Assert.That(ErrorsOf(empty)["caseIds"], Is.EqualTo(new[] { "Select at least one case." }));
            Assert.That(ErrorsOf(nulls)["caseIds"], Is.EqualTo(new[] { "Select at least one case." }));
            Assert.That(ErrorsOf(absent)["caseIds"], Is.EqualTo(new[] { "Select at least one case." }));
        });
    }

    [Test]
    public void Should_CollectEveryFieldError_When_TheSelectionAndThePayloadAreBothWrong()
    {
        var errors = ErrorsOf(new BulkOperationBody(BulkOperationAction.SET_STATUS, [], false, null));

        Assert.That(errors.Keys, Is.EquivalentTo(new[] { "caseIds", "lifecycleStatus" }));
    }

    [Test]
    public void Should_AcceptTheCapAndRefuseOneOverIt()
    {
        var atCap = Enumerable.Range(0, BulkOperations.MaxSelection).Select(index => (Guid?)new Guid(index + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1])).ToList();
        var overCap = atCap.Append(Guid.Parse("0193f000-0000-7000-8000-00000000ffff")).ToList();
        var payload = Payload(status: LifecycleStatus.DRAFT);

        Assert.Multiple(() =>
        {
            Assert.That(ValidOf(new BulkOperationBody(BulkOperationAction.SET_STATUS, atCap, false, payload)).CaseIds, Has.Count.EqualTo(500));
            Assert.That(ErrorsOf(new BulkOperationBody(BulkOperationAction.SET_STATUS, overCap, false, payload))["caseIds"],
                Is.EqualTo(new[] { "Select at most 500 cases at a time. This selection has 501." }));
        });
    }

    [Test]
    public void Should_CollapseADuplicatedIdAndKeepTheCallersOrder()
    {
        var parsed = ValidOf(Operation(BulkOperationAction.SET_STATUS, Payload(status: LifecycleStatus.DRAFT), CaseB, CaseA, CaseB, null, CaseA));

        Assert.That(parsed.CaseIds, Is.EqualTo(new[] { CaseB, CaseA }));
    }

    [TestCase(null, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    public void Should_DefaultToAPreview_When_DryRunIsAbsent(bool? dryRun, bool preview) =>
        Assert.That(new BulkOperationBody(BulkOperationAction.SET_STATUS, [CaseA], dryRun, null).IsPreview, Is.EqualTo(preview));

    [Test]
    public void Should_GiveAnEngineerTheLeadOnlyAdvice_And_AViewerTheGenericOne()
    {
        var approve = new BulkCommand.SetStatus(LifecycleStatus.APPROVED);

        Assert.Multiple(() =>
        {
            Assert.That(BulkOperations.Refusal(approve, mayEditCases: true), Does.Contain("test lead").And.Contain("review"));
            Assert.That(BulkOperations.Refusal(approve, mayEditCases: false), Is.EqualTo("You do not have permission to change cases in this project."));
            Assert.That(BulkOperations.Refusal(new BulkCommand.SetStatus(LifecycleStatus.DRAFT), mayEditCases: true), Is.EqualTo("You do not have permission to change cases in this project."));
            Assert.That(BulkOperations.Refusal(new BulkCommand.AddTags(["x"]), mayEditCases: true), Is.EqualTo("You do not have permission to change cases in this project."));
            Assert.That(BulkOperations.Refusal(approve, true), Does.Not.Contain("case:approve"), "a key is not actionable by someone who cannot grant it");
        });
    }

    [Test]
    public void Should_PriceTheLadderWithTheCaseKeys() =>
        Assert.That(BulkOperations.CaseKeys, Is.EqualTo(new LifecycleLadder.Keys(BulkOperations.EditCase, BulkOperations.ApproveCase)));
}
