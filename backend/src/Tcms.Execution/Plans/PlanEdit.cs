namespace Tcms.Execution.Plans;

/// <summary>
/// A validated plan write — the Java <c>PlanEdit</c>. Every error of a request is collected, and its messages are the Java's.
/// A null criteria list is "not sent", which the columns keep apart from an empty one.
/// </summary>
internal sealed record PlanEdit(
    string Name,
    string? Description,
    string? MilestoneName,
    DateOnly? MilestoneDate,
    PlanScope Scope,
    string? ScopeText,
    string? OutOfScopeText,
    IReadOnlyList<CriterionBody>? EntryCriteria,
    IReadOnlyList<CriterionBody>? ExitCriteria)
{
    public const int MaxName = 200;
    public const int MaxDescription = 2000;
    public const int MaxMilestoneName = 200;
    public const int MaxScopeItems = 2000;
    public const int MaxCriteria = 50;
    public const int MaxCriterionLabel = 200;
    public const int MaxScopeText = 20_000;
    public const int MaxSectionName = 200;
    public const int MaxSections = 100;
    public const int MaxTag = 60;

    internal abstract record Outcome
    {
        internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        internal sealed record Valid(PlanEdit Edit) : Outcome;
    }

    /// <summary>The suites a request names, the unsectioned arm and every section's, deduped: what the live-id read is asked.</summary>
    public static IReadOnlyList<Guid> RequestedSuiteIds(PlanWriteBody request) =>
        Distinct([.. SectionsOf(request).SelectMany(section => section.SuiteIds ?? []), .. request.SuiteIds ?? []]);

    /// <summary><see cref="RequestedSuiteIds"/> for cases.</summary>
    public static IReadOnlyList<Guid> RequestedCaseIds(PlanWriteBody request) =>
        Distinct([.. SectionsOf(request).SelectMany(section => section.CaseIds ?? []), .. request.CaseIds ?? []]);

    /// <summary>A create is an edit of nothing: an absent list and an empty one are the same request.</summary>
    public static Outcome ValidateCreate(PlanWriteBody request, IReadOnlySet<Guid> liveSuiteIds, IReadOnlySet<Guid> liveCaseIds) =>
        ValidateUpdate(request, PlanScope.Empty(), liveSuiteIds, liveCaseIds);

    /// <summary>
    /// An absent list keeps what is <paramref name="stored"/> and <c>[]</c> clears it; an absent scalar clears. A stored id is
    /// checked like a sent one, so a suite deleted since is surfaced and not written back.
    /// </summary>
    public static Outcome ValidateUpdate(
        PlanWriteBody request, PlanScope stored, IReadOnlySet<Guid> liveSuiteIds, IReadOnlySet<Guid> liveCaseIds)
    {
        var errors = new FieldErrors();

        var name = TrimToNull(request.Name);
        if (name is null)
        {
            errors.Add("name", "Enter a plan name.");
        }
        else if (name.Length > MaxName)
        {
            errors.Add("name", $"Keep the name under {MaxName} characters.");
        }

        var description = Bounded(request.Description, "description", MaxDescription, "the description", errors);
        var milestoneName = Bounded(request.MilestoneName, "milestoneName", MaxMilestoneName, "the milestone name", errors);
        var scope = ValidateScope(request, stored, liveSuiteIds, liveCaseIds, errors);
        var entry = ValidateCriteria(request.EntryCriteria, "entryCriteria", errors);
        var exit = ValidateCriteria(request.ExitCriteria, "exitCriteria", errors);
        var scopeText = Bounded(request.ScopeText, "scopeText", MaxScopeText, "this", errors);
        var outOfScopeText = Bounded(request.OutOfScopeText, "outOfScopeText", MaxScopeText, "this", errors);

        return errors.IsEmpty
            ? new Outcome.Valid(new PlanEdit(
                name!, description, milestoneName, request.MilestoneDate, scope, scopeText, outOfScopeText, entry, exit))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    private static IEnumerable<PlanSectionBody> SectionsOf(PlanWriteBody request) =>
        (request.Sections ?? []).OfType<PlanSectionBody>();

    private static string? Bounded(string? submitted, string field, int max, string what, FieldErrors errors)
    {
        var text = TrimToNull(submitted);
        if (text?.Length > max)
        {
            errors.Add(field, $"Keep {what} under {max} characters.");
        }

        return text;
    }

    private static PlanScope ValidateScope(
        PlanWriteBody request, PlanScope stored, IReadOnlySet<Guid> liveSuiteIds, IReadOnlySet<Guid> liveCaseIds, FieldErrors errors)
    {
        var scope = PlanScope.Of(
            request.SuiteIds ?? stored.SuiteIds.Cast<Guid?>(),
            request.CaseIds ?? stored.CaseIds.Cast<Guid?>(),
            request.Tags is null ? stored.Tags : NormalizeTags(request.Tags, "tags", errors),
            request.Sections is null ? stored.Sections : ValidateSections(request.Sections, errors));

        if (scope.ItemCount() > MaxScopeItems)
        {
            errors.Add("suiteIds", $"Add at most {MaxScopeItems} suites, cases and tags to a plan's scope.");
            return scope;
        }

        if (!scope.AllSuiteIds().All(liveSuiteIds.Contains))
        {
            errors.Add("suiteIds", "One of the selected suites is not in this project any more.");
        }

        if (!scope.AllCaseIds().All(liveCaseIds.Contains))
        {
            errors.Add("caseIds", "One of the selected cases is not in this project any more.");
        }

        return scope;
    }

    private static List<PlanScope.Section> ValidateSections(IReadOnlyList<PlanSectionBody?> submitted, FieldErrors errors)
    {
        if (submitted.Count > MaxSections)
        {
            errors.Add("sections", $"Add at most {MaxSections} sections to a plan.");
            return [];
        }

        var sections = new List<PlanScope.Section>(submitted.Count);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var section in submitted.OfType<PlanSectionBody>())
        {
            var name = TrimToNull(section.Name);
            if (name is null)
            {
                errors.Add("sections", "Give every section a name.");
            }
            else if (name.Length > MaxSectionName)
            {
                errors.Add("sections", $"Keep a section name under {MaxSectionName} characters.");
            }
            else if (!names.Add(name))
            {
                errors.Add("sections", $"Two sections are called '{name}'. Give each one its own name.");
            }
            else
            {
                sections.Add(new PlanScope.Section(
                    name,
                    sections.Count,
                    Distinct(section.SuiteIds),
                    Distinct(section.CaseIds),
                    NormalizeTags(section.Tags, "sections", errors)));
            }
        }

        return sections;
    }

    private static List<string> NormalizeTags(IReadOnlyList<string?>? submitted, string field, FieldErrors errors)
    {
        var tags = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tag in (submitted ?? []).Select(TrimToNull).OfType<string>())
        {
            if (tag.Length > MaxTag)
            {
                errors.Add(field, $"Keep each tag under {MaxTag} characters.");
            }
            else if (seen.Add(tag))
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    private static List<CriterionBody>? ValidateCriteria(IReadOnlyList<CriterionBody?>? submitted, string field, FieldErrors errors)
    {
        if (submitted is null)
        {
            return null;
        }

        if (submitted.Count > MaxCriteria)
        {
            errors.Add(field, $"Add at most {MaxCriteria} criteria.");
            return [];
        }

        var normalized = new List<CriterionBody>(submitted.Count);
        foreach (var criterion in submitted.OfType<CriterionBody>())
        {
            var metric = TrimToNull(criterion.Metric);
            var op = TrimToNull(criterion.Op);
            var label = TrimToNull(criterion.Label);

            if (metric is null || !PlanCriteria.Metrics.Contains(metric))
            {
                errors.Add(field, $"'{criterion.Metric ?? "null"}' is not a metric a plan can be gated on. Valid metrics: "
                    + $"{string.Join(", ", PlanCriteria.Metrics.Order(StringComparer.Ordinal))}.");
            }
            else if (!PlanCriteria.IsKnownOperator(op))
            {
                errors.Add(field, $"'{criterion.Op ?? "null"}' is not a comparison this gate can make. "
                    + "Valid operators: >=, >, <=, <, =, !=.");
            }
            else if (criterion.Value is not { } value || !double.IsFinite(value))
            {
                errors.Add(field, $"Give {metric} a number to compare against.");
            }
            else if (label?.Length > MaxCriterionLabel)
            {
                errors.Add(field, $"Keep a criterion's label under {MaxCriterionLabel} characters.");
            }
            else
            {
                normalized.Add(new CriterionBody(metric, op, value, label));
            }
        }

        return normalized;
    }

    private static List<Guid> Distinct(IReadOnlyList<Guid?>? ids) => ids is null ? [] : [.. ids.OfType<Guid>().Distinct()];

    /// <summary>The Java <c>trimToNull</c>, for this module's validators.</summary>
    internal static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
