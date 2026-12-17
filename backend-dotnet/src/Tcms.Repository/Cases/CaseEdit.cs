using System.Text.Json;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using TestCaseRow = Tcms.Repository.Persistence.TestCase;
using TestStepRow = Tcms.Repository.Persistence.TestStep;

namespace Tcms.Repository.Cases;

/// <summary>
/// A validated, normalized edit to one case — everything <c>TestCase.ApplyEdit</c> needs and nothing it has to check (the Java
/// <c>CaseEdit</c>). The request is normalized in one place before it reaches anything that acts on it, so no service, entity or
/// query re-derives whether the input was acceptable.
/// </summary>
/// <remarks>
/// <para>
/// Every rule here is also in the SPA, deliberately: the client's copy puts the message on the field without a round trip, and this
/// copy exists because the client is not a security boundary. The messages are the SPA's, word for word. Three of the rules are also
/// in the database (<c>ck_not_automatable_reason</c>, the <c>step_format</c> check, <c>ck_test_step_one_data</c>).
/// </para>
/// <para>
/// This record is what <see cref="CaseVersions"/> hashes, so every collection preserves order or is sorted: <c>ClassificationValueIds</c>
/// and <c>DeclinedConditionIds</c> are sets (sorted, in the Java's UUID order), the two condition lists and the steps are positions.
/// Tags are deliberately not on it: a tag is not authored content, and hashing it would write a version whose diff shows nothing.
/// </para>
/// </remarks>
internal sealed record CaseEdit(
    string Title,
    Guid? SuiteId,
    string? Description,
    string? Objective,
    string? ExpectedOutcome,
    StepFormat StepFormat,
    Priority Priority,
    Priority? Severity,
    AutomationStatus AutomationStatus,
    string? AutomationKey,
    string? NotAutomatableReason,
    int? EstimatedDurationSec,
    IReadOnlyList<CaseEdit.StepEdit> Steps,
    IReadOnlyList<Guid> ClassificationValueIds,
    IReadOnlyList<Guid> PreconditionIds,
    IReadOnlyList<Guid> PostconditionIds,
    IReadOnlyList<Guid> DeclinedConditionIds,
    string? ChangeComment)
{
    /// <summary>The longest title the SPA's editor accepts. The column itself is unbounded <c>TEXT</c>.</summary>
    public const int MaxTitle = 300;

    /// <summary>The longest tag; equal to a suite tag rule's cap, since a rule longer than a tag can be never matches.</summary>
    public const int MaxTag = 60;

    /// <summary>Larger than this is a file, not a step argument.</summary>
    public const int MaxDocString = 64 * 1024;

    public const int MaxTableRows = 200;
    public const int MaxTableCells = 50;
    public const int MaxTableCell = 4 * 1024;

    private const string Unsupported = "This field cannot be changed here yet.";

    /// <summary>One step, normalized. <c>Position</c> is the payload's order and is never sent. At most one of the three data spellings is set.</summary>
    internal sealed record StepEdit(
        Guid? Id,
        StepKeyword? Keyword,
        string Action,
        string? TestData,
        string? ExpectedResult,
        string? DocString,
        IReadOnlyList<IReadOnlyList<string>>? DataTable);

    /// <summary>The edit, or the reasons it was refused. Sealed, so the mapping is exhaustive.</summary>
    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        /// <param name="Tags">The case's tags after this save, or null for "leave them alone". Beside the edit, not on it: see the type's remarks.</param>
        public sealed record Valid(CaseEdit Edit, IReadOnlyList<string>? Tags) : Outcome;
    }

    /// <summary>
    /// Whether the payload has to state the procedure. <c>Required</c> is the update of a case that already has one: what is refused is
    /// emptying a procedure that exists. <c>Deferred</c> is a create, and a reconstruction of a stored row: since §200 a stub is a legal
    /// row, and a validator that refused one would disagree with the database about which cases exist.
    /// </summary>
    internal enum ProcedureRule
    {
        Required,
        Deferred,
    }

    /// <summary>Validates and normalizes a request against the case it targets; every field's errors are collected, none short-circuits.</summary>
    public static Outcome Validate(CaseRequest request, CaseEditContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        var errors = new FieldErrors();

        RefuseUnsupported(request, context, errors);
        var classification = NormalizeClassification(request.ClassificationValueIds, context, errors);
        var preconditions = NormalizeConditions(request.Preconditions, "preconditions", context.AcceptableConditionIds, context.StoredPreconditionIds, errors);
        var postconditions = NormalizeConditions(request.Postconditions, "postconditions", context.AcceptableConditionIds, context.StoredPostconditionIds, errors);
        var declined = NormalizeDeclines(request.DeclinedConditionIds, context, errors);
        var tags = NormalizeTags(request.Tags, errors);

        var title = TrimToNull(request.Title);
        if (title is null)
        {
            errors.Add("title", "Enter a title.");
        }
        else if (title.Length > MaxTitle)
        {
            errors.Add("title", $"Keep the title under {MaxTitle} characters.");
        }

        // A null suiteId is an UNFILED case: a suite is a resolvable collection, so filing is one way of belonging, not a precondition.
        // What remains is the point: a suite id must name a live suite OF THIS PROJECT, or the case vanishes from both projects' trees.
        if (request.SuiteId is { } suiteId && !context.LiveSuiteIds.Contains(suiteId))
        {
            errors.Add("suiteId", "That suite is not in this project.");
        }

        if (request.StepFormat is null)
        {
            errors.Add("stepFormat", "Choose a step format.");
        }

        var steps = NormalizeSteps(request.Steps, request.StepFormat, context.ExistingStepIds, errors);

        // "Nothing was SENT", not "nothing survived validation": a payload whose only step was rejected arrives with an empty list, and
        // telling the reader to add a step beneath the sentence explaining why theirs was refused contradicts it.
        if (context.Procedure == ProcedureRule.Required && request.Steps is not { Count: > 0 })
        {
            errors.Add("steps", "Add at least one step.");
        }

        if (request.Priority is null)
        {
            errors.Add("priority", "Choose a priority.");
        }

        var automationKey = TrimToNull(request.AutomationKey);
        var notAutomatable = TrimToNull(request.NotAutomatableReason);
        if (request.AutomationStatus is null)
        {
            errors.Add("automationStatus", "Choose an automation status.");
        }

        if (request.AutomationStatus == AutomationStatus.NOT_AUTOMATABLE && notAutomatable is null)
        {
            errors.Add("notAutomatableReason", "Say why this case cannot be automated.");
        }

        if (request.AutomationStatus == AutomationStatus.AUTOMATED && automationKey is null)
        {
            errors.Add("automationKey", "Give the automated test that covers this case, so results can be matched to it.");
        }

        if (automationKey is not null && context.TakenAutomationKeys.Contains(automationKey))
        {
            errors.Add("automationKey", "Another case in this company already reports under that key.");
        }

        if (request.EstimatedDurationSec is < 0)
        {
            errors.Add("estimatedDurationSec", "Enter a whole number of seconds.");
        }

        if (!errors.IsEmpty
            || title is null
            || request.StepFormat is not { } stepFormat
            || request.Priority is not { } priority
            || request.AutomationStatus is not { } automationStatus)
        {
            return new Outcome.Invalid(errors.ToDictionary());
        }

        return new Outcome.Valid(
            new CaseEdit(
                title,
                request.SuiteId,
                TrimToNull(request.Description),
                TrimToNull(request.Objective),
                TrimToNull(request.ExpectedOutcome),
                stepFormat,
                priority,
                request.Severity,
                automationStatus,
                // Cleared unless the status means something reports here, or a case switched to MANUAL keeps reserving a CI identifier
                // no runner will use, and the company-unique index refuses it to the case that needs it.
                automationStatus == AutomationStatus.AUTOMATED ? automationKey : null,
                automationStatus == AutomationStatus.NOT_AUTOMATABLE ? notAutomatable : null,
                request.EstimatedDurationSec,
                steps,
                classification,
                preconditions,
                postconditions,
                declined,
                TrimToNull(request.ChangeComment)),
            tags);
    }

    /// <summary>
    /// The authored content a <em>stored</em> case currently has, as an edit — for a write that changed one field and still owes a version
    /// that describes the whole case (the bulk actions). It goes back through <see cref="Validate"/> so there is one normalizer and the
    /// two paths cannot disagree about a hash. Null when the stored row does not validate; the caller skips that case with a reason.
    /// </summary>
    /// <remarks>
    /// <c>ChangeComment</c> is null: it is hashed, and "changed in bulk" would make the next ordinary save differ by the comment alone.
    /// </remarks>
    public static CaseEdit? Of(
        TestCaseRow row,
        IReadOnlyList<TestStepRow> steps,
        IReadOnlySet<Guid> liveSuiteIds,
        IReadOnlySet<Guid> storedClassificationValueIds,
        IReadOnlyList<Guid> storedPreconditionIds,
        IReadOnlyList<Guid> storedPostconditionIds,
        IReadOnlyList<Guid> storedDeclinedIds,
        IReadOnlySet<string> takenAutomationKeys)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(storedDeclinedIds);
        var outcome = Validate(
            AsRequest(row, steps),
            new CaseEditContext(
                liveSuiteIds,
                steps.Select(step => step.Id).ToHashSet(),
                ClassificationVocabulary.None,
                storedClassificationValueIds,
                new HashSet<Guid>(),
                storedPreconditionIds,
                storedPostconditionIds,
                new HashSet<Guid>(),
                // The retention bound is the stored set itself: "retain all of it". The caller narrows it for a move.
                storedDeclinedIds.ToHashSet(),
                storedDeclinedIds,
                takenAutomationKeys,
                null,
                [],
                ProcedureRule.Deferred));
        return outcome is Outcome.Valid valid ? valid.Edit : null;
    }

    /// <summary>
    /// A stored case, spelled as the request that would store it again unchanged: the base of a <c>PATCH</c>'s overlay and the input of
    /// <see cref="Of"/>. Everything a request may carry that a row does not is null — the five collections whose null is "leave alone",
    /// the two refused fields, and the change comment.
    /// </summary>
    public static CaseRequest AsRequest(TestCaseRow row, IReadOnlyList<TestStepRow> steps)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(steps);
        return new CaseRequest(
            row.Title,
            row.SuiteId,
            row.Description,
            row.Objective,
            row.ExpectedOutcome,
            ContractEnum.Parse<StepFormat>(row.StepFormat),
            ContractEnum.Parse<Priority>(row.Priority),
            row.Severity is { } severity ? ContractEnum.Parse<Priority>(severity) : null,
            ContractEnum.Parse<AutomationStatus>(row.AutomationStatus),
            row.AutomationKey,
            row.NotAutomatableReason,
            row.EstimatedDurationSec,
            [.. steps.Select(step => new StepRequest(
                step.Id,
                step.Keyword,
                step.Action,
                step.TestData,
                step.ExpectedResult,
                step.Docstring,
                step.Datatable is { } table ? TableOf(table) : null))],
            null,
            null,
            null,
            null,
            null,
            null,
            null,
            null);
    }

    private static IReadOnlyList<IReadOnlyList<string?>?>? TableOf(string stored) =>
        JsonSerializer.Deserialize<string[][]>(stored) is { } rows ? [.. rows.Select(cells => (IReadOnlyList<string?>?)cells)] : null;

    /// <summary>Every condition id the payload names across both lists: what the library half of "acceptable" is resolved from. Empty for most saves, so most saves run no query.</summary>
    public static IReadOnlySet<Guid> ReferencedConditionIds(
        IReadOnlyList<Suites.ConditionRefBody?>? preconditions, IReadOnlyList<Suites.ConditionRefBody?>? postconditions) =>
        (preconditions ?? []).Concat(postconditions ?? [])
            .Select(entry => entry?.ConditionId)
            .OfType<Guid>()
            .ToHashSet();

    /// <summary>Blank is the same as absent for every optional text field: a cleared form field and a never-filled one must not be two values that render alike.</summary>
    public static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// Trimmed, blanks dropped, duplicates collapsed, order kept. Null in, null out: "leave them alone" is the one instruction a reconcile
    /// must tell from "clear them". An over-long tag is a field error and not a truncation: a shortened tag stops matching the suite tag
    /// rule it was written for.
    /// </summary>
    private static List<string>? NormalizeTags(IReadOnlyList<string?>? submitted, FieldErrors errors)
    {
        if (submitted is null)
        {
            return null;
        }

        var distinct = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in submitted)
        {
            if (TrimToNull(raw) is not { } tag)
            {
                continue;
            }

            if (tag.Length > MaxTag)
            {
                errors.Add("tags", $"Keep each tag under {MaxTag} characters.");
                continue;
            }

            if (seen.Add(tag))
            {
                distinct.Add(tag);
            }
        }

        return distinct;
    }

    /// <summary>
    /// Checked against what the project offers, then sorted and de-duplicated so the same values chosen in two orders are one
    /// classification and hash alike. A refusal still returns a list: every field's errors are collected before deciding. A second
    /// <em>different</em> value on a SINGLE axis is refused rather than first-wins, because the database's trigger would answer a 500.
    /// </summary>
    private static List<Guid> NormalizeClassification(IReadOnlyList<Guid?>? submitted, CaseEditContext context, FieldErrors errors)
    {
        if (submitted is null)
        {
            return [.. context.StoredClassificationValueIds.Order(JavaUuidOrder.Instance)];
        }

        var distinct = new HashSet<Guid>();
        var singleAxesTaken = new HashSet<Guid>();
        foreach (var valueId in submitted)
        {
            if (valueId is not { } value || !distinct.Add(value))
            {
                continue;
            }

            if (context.Vocabulary.DimensionOf(value) is not { } dimensionId)
            {
                errors.Add("classificationValueIds", "That value is not one this project offers.");
                continue;
            }

            if (context.Vocabulary.AllowsOnlyOneValue(dimensionId) && !singleAxesTaken.Add(dimensionId))
            {
                errors.Add("classificationValueIds", $"Choose one {context.Vocabulary.NameOf(dimensionId)}, not several.");
            }
        }

        return [.. distinct.Order(JavaUuidOrder.Instance)];
    }

    /// <summary>
    /// The declined inherited attachments: a set, so sorted. A submitted id outside <c>Declinable</c> is refused (one message for four
    /// causes, so nothing confirms a row the caller may not read); the stored declines no list showed are ADDED BACK so the hash says what
    /// the case declines after this save, and the result is bounded by what the case's suite still imposes. Absent is "leave them alone".
    /// </summary>
    private static List<Guid> NormalizeDeclines(IReadOnlyList<Guid?>? submitted, CaseEditContext context, FieldErrors errors)
    {
        if (submitted is null)
        {
            return [.. context.StoredDeclinedIds.Distinct().Where(context.RetainedAttachmentIds.Contains).Order(JavaUuidOrder.Instance)];
        }

        var chosen = new HashSet<Guid>();
        foreach (var attachmentId in submitted)
        {
            if (attachmentId is not { } attachment || !chosen.Add(attachment))
            {
                continue;
            }

            if (!context.DeclinableAttachmentIds.Contains(attachment))
            {
                errors.Add("declinedConditionIds", "That condition is not one this case inherits.");
            }
        }

        var effective = new HashSet<Guid>(chosen);
        effective.UnionWith(context.StoredDeclinedIds.Where(attachment => !context.DeclinableAttachmentIds.Contains(attachment)));
        return [.. effective.Where(context.RetainedAttachmentIds.Contains).Order(JavaUuidOrder.Instance)];
    }

    /// <summary>
    /// One of the two condition lists. Absent is "leave it alone" (the stored value, unvalidated, so a library change cannot refuse a save
    /// that does not touch conditions); empty detaches all. The membership rule is the union of this project's live library entries and what
    /// the case already attaches — the library half stops a sibling project's condition, the stored half stops a retired one making a case
    /// unsaveable. Duplicates collapse; order is the content and is kept.
    /// </summary>
    private static List<Guid> NormalizeConditions(
        IReadOnlyList<Suites.ConditionRefBody?>? submitted,
        string field,
        IReadOnlySet<Guid> acceptable,
        IReadOnlyList<Guid> stored,
        FieldErrors errors)
    {
        if (submitted is null)
        {
            return [.. stored];
        }

        var distinct = new List<Guid>();
        foreach (var entry in submitted)
        {
            if (entry is null)
            {
                continue;
            }

            if (entry.InlineBody is not null)
            {
                errors.Add(field, "Attach a condition from the library. Inline conditions are not supported yet.");
                continue;
            }

            if (entry.ConditionId is not { } conditionId)
            {
                errors.Add(field, "Choose a condition.");
                continue;
            }

            if (!acceptable.Contains(conditionId))
            {
                errors.Add(field, "That condition is not one this project offers.");
                continue;
            }

            if (!distinct.Contains(conditionId))
            {
                distinct.Add(conditionId);
            }
        }

        return distinct;
    }

    /// <summary>
    /// <c>ownerId</c> and <c>automationTags</c> are refused when they would CHANGE something: both are served by the GET, so a caller
    /// sending back what it read must not be refused for two fields it never touched. No path writes either column, and silently
    /// ignoring a changed value is the save-that-lies this boundary exists to avoid.
    /// </summary>
    private static void RefuseUnsupported(CaseRequest request, CaseEditContext context, FieldErrors errors)
    {
        if (request.OwnerId is { } owner && owner != context.StoredOwnerId)
        {
            errors.Add("ownerId", Unsupported);
        }

        if (request.AutomationTags is not null && !SameTags(request.AutomationTags, context.StoredAutomationTags))
        {
            errors.Add("automationTags", Unsupported);
        }
    }

    /// <summary>Order- and duplicate-insensitive, blanks dropped: <c>case_automation_tag</c> is a set and the read serves it sorted.</summary>
    private static bool SameTags(IReadOnlyList<string?> sent, IReadOnlyList<string> stored) =>
        ComparableTags(sent).SetEquals(ComparableTags(stored));

    private static HashSet<string> ComparableTags(IEnumerable<string?> tags) =>
        tags.Select(TrimToNull).OfType<string>().ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Position is the payload's order, never the client's: a supplied position can duplicate or skip and the table has no constraint that
    /// would refuse it. Every error is collected under <c>steps</c> and names its step number, because the editor renders one field per list.
    /// The lens rules: R1 (GHERKIN) every step needs a keyword; R2 (GHERKIN) the first may not be And/But; R3 (either) at most one data
    /// spelling. Over-size docstrings and tables are refused, never truncated.
    /// </summary>
    private static List<StepEdit> NormalizeSteps(
        IReadOnlyList<StepRequest?>? submitted, StepFormat? format, IReadOnlySet<Guid> existingStepIds, FieldErrors errors)
    {
        var normalized = new List<StepEdit>();
        if (submitted is null)
        {
            return normalized;
        }

        for (var index = 0; index < submitted.Count; index++)
        {
            var step = submitted[index];
            var number = index + 1;
            if (step is null || TrimToNull(step.Action) is not { } action)
            {
                errors.Add("steps", $"Describe the action for step {number}.");
                continue;
            }

            if (step.Id is { } id && !existingStepIds.Contains(id))
            {
                errors.Add("steps", $"Step {number} refers to a step that is not on this case.");
                continue;
            }

            var keyword = ParseKeyword(step.Keyword, number, errors);
            if (format == StepFormat.GHERKIN)
            {
                if (keyword is null && TrimToNull(step.Keyword) is null)
                {
                    // Guarded on the RAW value: an unrecognized keyword already has its own sentence, and "needs a keyword" beside it says the author sent nothing.
                    errors.Add("steps", $"Step {number} needs a keyword.");
                }
                else if (index == 0 && keyword is StepKeyword.AND or StepKeyword.BUT)
                {
                    errors.Add("steps", "The first step cannot be And/But.");
                }
            }

            var testData = TrimToNull(step.TestData);
            var docString = TrimToNull(step.DocString);
            var dataTable = NormalizeTable(step.DataTable, number, errors);

            if (new object?[] { testData, docString, dataTable }.Count(spelling => spelling is not null) > 1)
            {
                errors.Add("steps", $"Step {number} has more than one data field — keep test data, a doc string, or a table.");
                continue;
            }

            if (docString is { Length: > MaxDocString })
            {
                errors.Add("steps", $"The doc string on step {number} is longer than {MaxDocString} characters.");
                continue;
            }

            normalized.Add(new StepEdit(step.Id, keyword, action, testData, TrimToNull(step.ExpectedResult), docString, dataTable));
        }

        return normalized;
    }

    /// <summary>
    /// A table, bounded — or null. An empty outer list is null, not an empty grid nobody can remove. A row that is itself empty is kept (a
    /// Gherkin table legitimately has one), and cells are NOT trimmed: leading whitespace in a cell is content, and trimming would make the
    /// render of a parsed table differ from its file. A null cell is an empty string.
    /// </summary>
    private static List<IReadOnlyList<string>>? NormalizeTable(
        IReadOnlyList<IReadOnlyList<string?>?>? submitted, int number, FieldErrors errors)
    {
        if (submitted is not { Count: > 0 })
        {
            return null;
        }

        if (submitted.Count > MaxTableRows)
        {
            errors.Add("steps", $"The table on step {number} has more than {MaxTableRows} rows.");
            return null;
        }

        var table = new List<IReadOnlyList<string>>(submitted.Count);
        foreach (var row in submitted)
        {
            if (row is null)
            {
                errors.Add("steps", $"The table on step {number} has an empty row.");
                return null;
            }

            if (row.Count > MaxTableCells)
            {
                errors.Add("steps", $"A row of the table on step {number} has more than {MaxTableCells} cells.");
                return null;
            }

            var cells = new List<string>(row.Count);
            foreach (var cell in row)
            {
                var value = cell ?? string.Empty;
                if (value.Length > MaxTableCell)
                {
                    errors.Add("steps", $"A cell of the table on step {number} is longer than {MaxTableCell} characters.");
                    return null;
                }

                cells.Add(value);
            }

            table.Add(cells);
        }

        return table;
    }

    /// <summary>The contract spells a keyword as a nullable string while the column is an enum, so it is parsed and not trusted: an unrecognized one bound straight through would fail at the check constraint as a 500.</summary>
    private static StepKeyword? ParseKeyword(string? raw, int number, FieldErrors errors)
    {
        if (TrimToNull(raw) is not { } value)
        {
            return null;
        }

        var name = value.ToUpperInvariant();
        if (Enum.GetNames<StepKeyword>().Contains(name, StringComparer.Ordinal))
        {
            return Enum.Parse<StepKeyword>(name);
        }

        errors.Add("steps", $"Step {number} has an unrecognized keyword.");
        return null;
    }
}

/// <summary>
/// What <see cref="CaseEdit.Validate"/> needs to know about the world, resolved by the caller so the validation stays a pure function.
/// </summary>
/// <param name="LiveSuiteIds">The project's live suite ids; a suite outside the set would move the case into another project's folder.</param>
/// <param name="ExistingStepIds">The case's current step ids; an id outside would move another case's step, and its results, onto this one.</param>
/// <param name="Vocabulary">What this project's classification offers. A null request value is not validated against it.</param>
/// <param name="StoredClassificationValueIds">What the case carries now, restricted to values still offered. Used verbatim and unvalidated when the request omits the field.</param>
/// <param name="AcceptableConditionIds">This project's live library entries among those the payload names, unioned with what the case attaches.</param>
/// <param name="DeclinableAttachmentIds">The inherited attachments currently reaching the case whose library entry is live.</param>
/// <param name="RetainedAttachmentIds">Every attachment reaching the case's suite AFTER this save: the bound a decline must still sit inside.</param>
/// <param name="TakenAutomationKeys">Which keys among those in play another case already holds. The index does not exclude soft-deleted rows, so a retired case keeps its CI identifier reserved.</param>
/// <param name="StoredOwnerId">The row's owner, for the refused-field comparison.</param>
internal sealed record CaseEditContext(
    IReadOnlySet<Guid> LiveSuiteIds,
    IReadOnlySet<Guid> ExistingStepIds,
    ClassificationVocabulary Vocabulary,
    IReadOnlySet<Guid> StoredClassificationValueIds,
    IReadOnlySet<Guid> AcceptableConditionIds,
    IReadOnlyList<Guid> StoredPreconditionIds,
    IReadOnlyList<Guid> StoredPostconditionIds,
    IReadOnlySet<Guid> DeclinableAttachmentIds,
    IReadOnlySet<Guid> RetainedAttachmentIds,
    IReadOnlyList<Guid> StoredDeclinedIds,
    IReadOnlySet<string> TakenAutomationKeys,
    Guid? StoredOwnerId,
    IReadOnlyList<string> StoredAutomationTags,
    CaseEdit.ProcedureRule Procedure);
