using Tcms.Http.Contract;
using Tcms.Repository.Cases;
using Tcms.Repository.Persistence;

namespace Tcms.Repository.Bulk;

/// <summary>
/// Validates a bulk request and says which permission it needs — the two questions that must be answered before a transaction opens (the Java
/// <c>BulkOperations</c>). Pure and static: no repository, no clock, no context, so a 400 is raised before any row is read and the whole class is
/// testable without a database.
/// </summary>
internal static class BulkOperations
{
    /// <summary>The permission every bulk action needs, except the one that needs more. Not <c>project:read</c>: every role holds that, so a write gated on it is one a Viewer may perform.</summary>
    public const string EditCase = "case:edit";

    /// <summary>
    /// The single gate on the review state machine (plan §6g), and the reason this endpoint cannot be gated on one constant. The roles spec grants it
    /// to Instance Admin, Company Admin and Test Lead and explicitly not to Test Engineer, who holds <c>case:edit</c>: a bulk endpoint gated on
    /// <c>case:edit</c> alone would let a Test Engineer approve two hundred cases at once, silently.
    /// </summary>
    public const string ApproveCase = "case:approve";

    /// <summary>
    /// The two keys a case's ladder is gated on, for <see cref="LifecycleLadder.PermissionFor"/>. The request-level gate cannot use it: the edge a
    /// row travels is not known until the row is read, so the service applies it per row — which is the half that was missing until §75, when a Test
    /// Engineer could select two hundred approved cases, ask for <c>DRAFT</c> and rescind a lead's sign-off.
    /// </summary>
    public static LifecycleLadder.Keys CaseKeys => CaseStatusService.Keys;

    /// <summary>Matches <c>BulkOperation.caseIds.maxItems</c>.</summary>
    public const int MaxSelection = 500;

    /// <summary>Valid, with the parsed command and the de-duplicated selection; or the field errors.</summary>
    public abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Valid(BulkCommand Command, IReadOnlyList<Guid> CaseIds) : Outcome;

        /// <summary>Field name to messages, so the SPA lands each one on its control.</summary>
        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;
    }

    /// <summary>
    /// The sentence to show a caller this operation refused. It depends on what the caller <em>can</em> do, not only on what they asked for: a Test
    /// Engineer refused an approval holds <c>case:edit</c>, so "you cannot change cases here" is false and would send them to ask for a permission
    /// they hold, while a Viewer told to submit for review is sent to a second thing they will also be refused.
    /// </summary>
    /// <param name="mayEditCases">Whether the caller holds <c>case:edit</c> on this project: the fact that tells the two refusals apart.</param>
    public static string Refusal(BulkCommand command, bool mayEditCases)
    {
        ArgumentNullException.ThrowIfNull(command);
        return mayEditCases && command is BulkCommand.SetStatus { Target: LifecycleStatus.APPROVED }
            ? "Only a test lead can approve cases. Submit them for review instead."
            : "You do not have permission to change cases in this project.";
    }

    /// <summary>
    /// Binds the request to a command, or reports every field that is wrong. Every problem is collected rather than stopping at the first, so a form
    /// does not reveal one error per round trip.
    /// </summary>
    public static Outcome Parse(BulkOperationBody? request)
    {
        if (request?.Action is not { } action)
        {
            // Unrecoverable: every other check is a question about the action.
            return Invalid("action", "Choose an operation.");
        }

        var errors = new FieldErrors();
        var caseIds = Distinct(request.CaseIds);
        if (caseIds.Count == 0)
        {
            errors.Add("caseIds", "Select at least one case.");
        }
        else if (caseIds.Count > MaxSelection)
        {
            errors.Add("caseIds", $"Select at most {MaxSelection} cases at a time. This selection has {caseIds.Count}.");
        }

        var command = Bind(action, request.Payload ?? BulkPayloadBody.Empty, errors);
        return errors.IsEmpty && command is not null
            ? new Outcome.Valid(command, caseIds)
            : new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>
    /// The per-action requirement, in one switch: null exactly when an error was recorded. <see cref="BulkOperationAction"/> is an enum, so
    /// the default arm is reachable only by a value the contract does not list, which is refused rather than guessed at.
    /// </summary>
    private static BulkCommand? Bind(BulkOperationAction action, BulkPayloadBody payload, FieldErrors errors)
    {
        switch (action)
        {
            case BulkOperationAction.SET_STATUS:
                if (payload.LifecycleStatus is not { } status)
                {
                    errors.Add("lifecycleStatus", "Choose a status.");
                    return null;
                }

                return new BulkCommand.SetStatus(status);

            // The alias. No payload is read, so sending one is not an error: a client that sends a consistent value is not wrong. A client that
            // sends a CONTRADICTING one is, and is refused: the request would otherwise be applied as something other than what it says.
            case BulkOperationAction.SUBMIT_FOR_REVIEW:
                if (payload.LifecycleStatus is { } other && other != LifecycleStatus.IN_REVIEW)
                {
                    errors.Add("lifecycleStatus", "SUBMIT_FOR_REVIEW always moves cases to In review. Use SET_STATUS to choose a different status.");
                    return null;
                }

                return new BulkCommand.SetStatus(LifecycleStatus.IN_REVIEW);

            case BulkOperationAction.SET_AUTOMATION_STATUS:
                if (payload.AutomationStatus is not { } automation)
                {
                    errors.Add("automationStatus", "Choose an automation status.");
                    return null;
                }

                var reason = Cases.CaseEdit.TrimToNull(payload.NotAutomatableReason);

                // The V1 check constraint, enforced here so it is a field error rather than a constraint violation surfacing as a 500 five hundred rows in.
                if (automation == AutomationStatus.NOT_AUTOMATABLE && reason is null)
                {
                    errors.Add("notAutomatableReason", "Say why these cases cannot be automated.");
                    return null;
                }

                // Carried only where the column allows it: a reason beside AUTOMATED would be a sentence explaining an impossibility nobody claims.
                return new BulkCommand.SetAutomationStatus(automation, automation == AutomationStatus.NOT_AUTOMATABLE ? reason : null);

            // No null check: a null ownerId is the unassign, not a missing argument.
            case BulkOperationAction.SET_OWNER:
                return new BulkCommand.SetOwner(payload.OwnerId);

            case BulkOperationAction.MOVE_TO_SUITE:
                if (payload.SuiteId is not { } suiteId)
                {
                    errors.Add("suiteId", "Choose a suite to move these cases into.");
                    return null;
                }

                return new BulkCommand.MoveToSuite(suiteId);

            case BulkOperationAction.ADD_TAGS:
                var tags = NormalizeTags(payload.Tags);
                if (tags.Count == 0)
                {
                    errors.Add("tags", "Type at least one tag.");
                    return null;
                }

                return new BulkCommand.AddTags(tags);

            case BulkOperationAction.ATTACH_CONDITIONS:
                if (payload.ConditionId is not { } attachId)
                {
                    errors.Add("conditionId", "Choose a condition.");
                    return null;
                }

                return new BulkCommand.AttachCondition(attachId, (payload.ConditionKind ?? BulkPayloadConditionKind.PRE).ToString());

            case BulkOperationAction.DETACH_CONDITIONS:
                if (payload.ConditionId is not { } detachId)
                {
                    errors.Add("conditionId", "Choose a condition.");
                    return null;
                }

                return new BulkCommand.DetachCondition(detachId);

            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, "Not a bulk action.");
        }
    }

    private static Outcome.Invalid Invalid(string field, string message)
    {
        var errors = new FieldErrors();
        errors.Add(field, message);
        return new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>
    /// The selection, de-duplicated, in the caller's order: the preview lists cases as they were selected on screen. Unconditional and silent — the
    /// same id twice is one case, and reporting it twice would break the arithmetic the dialog renders.
    /// </summary>
    private static List<Guid> Distinct(IReadOnlyList<Guid?>? ids) =>
        ids is null ? [] : [.. ids.OfType<Guid>().Distinct()];

    /// <summary>
    /// Trimmed, emptied-to-nothing, de-duplicated, order preserved. Case is <em>not</em> folded: <c>case_tag</c> has no collation making
    /// <c>@Regression</c> and <c>@regression</c> one row, so folding would store something other than what the author typed.
    /// </summary>
    private static List<string> NormalizeTags(IReadOnlyList<string?>? tags) =>
        tags is null ? [] : [.. tags.Select(Cases.CaseEdit.TrimToNull).OfType<string>().Distinct(StringComparer.Ordinal)];
}
