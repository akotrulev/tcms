using System.Text.Json.Nodes;
using Tcms.Http.Contract;
using Tcms.Repository.Cases;

namespace Tcms.Repository.Bulk;

/// <summary>
/// A bulk operation after validation — the request, with everything decidable already decided (the Java sealed <c>BulkCommand</c>).
/// </summary>
/// <remarks>
/// <para>
/// A closed family: the constructor is private, so the seven subtypes below are all there will be, and each fact a command answers about itself is
/// an <em>abstract member</em>, so an eighth subtype that forgets one is a compile error. C# has no exhaustive <c>switch</c> over an
/// open-ended abstract type, so the switches in the service and the verdict rules (which also need the context) fall back to a throwing default,
/// and <c>BulkCommandTests</c> reflects over the nested types so a subtype no test names fails there instead (plan 027 D27).
/// </para>
/// <para>
/// <see cref="ChangesAuthoredContent"/> is not cosmetic. <see cref="CaseVersions"/> hashes <c>CaseEdit</c>, whose members include the suite and the
/// automation status, so a move and an automation change are <em>authored content</em> and must write a version row like any edit: a bulk path
/// that changed them silently would leave the next single-case save computing a hash that no longer matches the newest stored version, and that save
/// would write a version attributing the bulk change to whoever saved next, in the one table whose job is answering who changed what.
/// </para>
/// </remarks>
internal abstract record BulkCommand
{
    private BulkCommand()
    {
    }

    /// <summary>
    /// Whether applying this changes a field <see cref="CaseVersions"/> hashes, and so whether a version row must be written. The other five
    /// touch the status, the owner, the tags and the conditions, none of which <c>CaseEdit</c> carries: that asymmetry is a fact about what is
    /// hashed, not a policy, which is why it is asked of the command and not configured somewhere.
    /// </summary>
    public abstract bool ChangesAuthoredContent { get; }

    /// <summary>
    /// The permission this command needs before a transaction opens — the floor, not the whole rule. Everything but a status change is editing,
    /// and editing is producing. A status change is priced per row by <c>LifecycleLadder.PermissionFor</c>, because the edge a row travels needs the
    /// stored status; this is the key every row needs at minimum: <c>case:approve</c> only when the target is <c>APPROVED</c>.
    /// </summary>
    public abstract string Permission { get; }

    /// <summary>The audit verb. Approving has its own so "who signed off" is one query.</summary>
    public abstract string AuditAction { get; }

    /// <summary>The one argument the audit row names beside the count: ids and enum names only, never a tag or a reason.</summary>
    protected abstract void NameArgument(JsonObject detail);

    /// <summary>The audit row's detail: <c>{"changed":n, …argument}</c>.</summary>
    public string AuditDetail(int changed)
    {
        var detail = new JsonObject { ["changed"] = changed };
        NameArgument(detail);
        return detail.ToJsonString();
    }

    /// <summary>Move to a lifecycle status. <c>SUBMIT_FOR_REVIEW</c> parses to this with <c>IN_REVIEW</c>, so one state change has one implementation.</summary>
    public sealed record SetStatus(LifecycleStatus Target) : BulkCommand
    {
        public override bool ChangesAuthoredContent => false;

        public override string Permission => Target == LifecycleStatus.APPROVED ? BulkOperations.ApproveCase : BulkOperations.EditCase;

        public override string AuditAction => Target == LifecycleStatus.APPROVED ? "case.bulk.approved" : "case.bulk.status_changed";

        protected override void NameArgument(JsonObject detail) => detail["lifecycleStatus"] = Target.ToString();
    }

    /// <param name="NotAutomatableReason">Non-null exactly when <paramref name="Target"/> is <c>NOT_AUTOMATABLE</c>.</param>
    public sealed record SetAutomationStatus(AutomationStatus Target, string? NotAutomatableReason) : BulkCommand
    {
        public override bool ChangesAuthoredContent => true;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.automation_status_changed";

        protected override void NameArgument(JsonObject detail) => detail["automationStatus"] = Target.ToString();
    }

    /// <param name="OwnerId">Null clears the owner.</param>
    public sealed record SetOwner(Guid? OwnerId) : BulkCommand
    {
        public override bool ChangesAuthoredContent => false;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.owner_changed";

        protected override void NameArgument(JsonObject detail) => detail["ownerId"] = OwnerId?.ToString("D");
    }

    public sealed record MoveToSuite(Guid SuiteId) : BulkCommand
    {
        public override bool ChangesAuthoredContent => true;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.moved";

        protected override void NameArgument(JsonObject detail) => detail["suiteId"] = SuiteId.ToString("D");
    }

    /// <param name="Tags">Normalized, de-duplicated, never empty.</param>
    public sealed record AddTags(IReadOnlyList<string> Tags) : BulkCommand
    {
        public override bool ChangesAuthoredContent => false;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.tagged";

        protected override void NameArgument(JsonObject detail) => detail["tagCount"] = Tags.Count;
    }

    /// <param name="Kind">The case-condition kind column: <c>PRE</c> or <c>POST</c>.</param>
    public sealed record AttachCondition(Guid ConditionId, string Kind) : BulkCommand
    {
        public override bool ChangesAuthoredContent => false;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.condition_attached";

        protected override void NameArgument(JsonObject detail)
        {
            detail["conditionId"] = ConditionId.ToString("D");
            detail["kind"] = Kind;
        }
    }

    public sealed record DetachCondition(Guid ConditionId) : BulkCommand
    {
        public override bool ChangesAuthoredContent => false;

        public override string Permission => BulkOperations.EditCase;

        public override string AuditAction => "case.bulk.condition_detached";

        protected override void NameArgument(JsonObject detail) => detail["conditionId"] = ConditionId.ToString("D");
    }
}
