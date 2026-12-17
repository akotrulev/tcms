using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Suites;

namespace Tcms.Repository.Cases;

/// <summary>
/// <c>TestCaseInput</c> as it arrives on the wire, every member nullable: the contract's required four are non-nullable on the
/// generated record, so <c>{}</c> would bind as a default rather than "absent", and the server must be able to answer "enter a
/// title". <c>Preconditions</c> and the other collections read <c>null</c> as "leave alone" and an empty list as "clear".
/// </summary>
/// <remarks>
/// <c>ownerId</c> and <c>automationTags</c> are declared so they can be refused when they would change something, never silently
/// dropped. <c>gherkinSource</c> is not declared: §255 made it a spelling of the steps, and an undeclared member is ignored.
/// </remarks>
internal sealed record CaseRequest(
    string? Title,
    Guid? SuiteId,
    string? Description,
    string? Objective,
    string? ExpectedOutcome,
    StepFormat? StepFormat,
    Priority? Priority,
    Priority? Severity,
    AutomationStatus? AutomationStatus,
    string? AutomationKey,
    string? NotAutomatableReason,
    int? EstimatedDurationSec,
    IReadOnlyList<StepRequest?>? Steps,
    string? ChangeComment,
    IReadOnlyList<Guid?>? ClassificationValueIds,
    IReadOnlyList<string?>? Tags,
    Guid? OwnerId,
    IReadOnlyList<string?>? AutomationTags,
    IReadOnlyList<ConditionRefBody?>? Preconditions,
    IReadOnlyList<ConditionRefBody?>? Postconditions,
    IReadOnlyList<Guid?>? DeclinedConditionIds)
{
    /// <summary>
    /// This request laid over the case as it stands (the Java <c>CaseUpdateRequest.overlay</c>): a member the caller did not
    /// mention is the member the case already has, so <c>{"title":"x"}</c> renames and touches nothing else.
    /// </summary>
    /// <remarks>
    /// <c>title</c>, <c>stepFormat</c>, <c>priority</c> and <c>automationStatus</c> come from the body as sent, so omitting one is
    /// still the 400 it has always been: <c>TestCaseInput.required</c> is one schema serving create and update. The change comment is
    /// about this save and is never inherited; the five collections already read null as "leave alone".
    /// </remarks>
    public static CaseRequest Overlay(CaseRequest stored, CaseRequest sent, PatchBody body)
    {
        ArgumentNullException.ThrowIfNull(stored);
        ArgumentNullException.ThrowIfNull(sent);
        ArgumentNullException.ThrowIfNull(body);
        return new CaseRequest(
            sent.Title,
            body.Has("suiteId") ? sent.SuiteId : stored.SuiteId,
            body.Has("description") ? sent.Description : stored.Description,
            body.Has("objective") ? sent.Objective : stored.Objective,
            body.Has("expectedOutcome") ? sent.ExpectedOutcome : stored.ExpectedOutcome,
            sent.StepFormat,
            sent.Priority,
            body.Has("severity") ? sent.Severity : stored.Severity,
            sent.AutomationStatus,
            body.Has("automationKey") ? sent.AutomationKey : stored.AutomationKey,
            body.Has("notAutomatableReason") ? sent.NotAutomatableReason : stored.NotAutomatableReason,
            body.Has("estimatedDurationSec") ? sent.EstimatedDurationSec : stored.EstimatedDurationSec,
            body.Has("steps") ? sent.Steps : stored.Steps,
            sent.ChangeComment,
            sent.ClassificationValueIds,
            sent.Tags,
            sent.OwnerId,
            sent.AutomationTags,
            sent.Preconditions,
            sent.Postconditions,
            sent.DeclinedConditionIds);
    }
}

/// <summary>
/// One step as submitted. <c>Keyword</c> is a string although the contract names the enum: <see cref="CaseEdit"/> parses it and
/// answers "Step 3 has an unrecognized keyword." on the field, where binding the enum would answer a deserialization failure.
/// <c>Id</c> is what makes a reorder safe: <c>step_result</c> rows reference it, so a step that keeps its id keeps its evidence.
/// </summary>
internal sealed record StepRequest(
    Guid? Id,
    string? Keyword,
    string? Action,
    string? TestData,
    string? ExpectedResult,
    string? DocString,
    IReadOnlyList<IReadOnlyList<string?>?>? DataTable);
