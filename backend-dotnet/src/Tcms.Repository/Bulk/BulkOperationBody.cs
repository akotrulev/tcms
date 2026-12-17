using Tcms.Http.Contract;

namespace Tcms.Repository.Bulk;

/// <summary>
/// <c>BulkOperation</c> as it binds (the Java <c>BulkOperationRequest</c>): every member nullable, because the contract's <c>action</c> and
/// <c>caseIds</c> are non-nullable and an absent <c>action</c> would otherwise bind as the first enum member and run <c>ATTACH_CONDITIONS</c>.
/// <c>dryRun</c> is a nullable with a default of <c>true</c>: a client that forgets the field gets a preview, not a mass edit.
/// </summary>
internal sealed record BulkOperationBody(BulkOperationAction? Action, IReadOnlyList<Guid?>? CaseIds, bool? DryRun, BulkPayloadBody? Payload)
{
    /// <summary>Whether this request wants a preview. Absent means yes.</summary>
    public bool IsPreview => DryRun is null or true;
}

/// <summary>
/// <c>BulkPayload</c> (the Java <c>BulkPayloadInput</c>): eight members and none of them validated here, because which one is required is decided
/// by the sibling <c>action</c> and there is no member present across all eight. <c>OwnerId</c> null is meaningful — it clears the owner.
/// </summary>
internal sealed record BulkPayloadBody(
    LifecycleStatus? LifecycleStatus,
    AutomationStatus? AutomationStatus,
    string? NotAutomatableReason,
    Guid? OwnerId,
    Guid? SuiteId,
    IReadOnlyList<string?>? Tags,
    Guid? ConditionId,
    BulkPayloadConditionKind? ConditionKind)
{
    /// <summary>An absent payload read as an empty one, so the parse never branches on null before it branches on the action.</summary>
    public static BulkPayloadBody Empty { get; } = new(null, null, null, null, null, null, null, null);
}
