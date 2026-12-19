namespace Tcms.Repository.Suites;

/// <summary>
/// A validated, normalized write to one suite — everything <c>Suite</c> needs and nothing it has to check. The Java
/// <c>SuiteEdit</c>: the request is normalized in one place before anything acts on it, so no service or query re-derives
/// whether the input was acceptable.
/// </summary>
/// <param name="TagRules">Null for "leave them alone" (the rename dialog sends neither list).</param>
/// <param name="CaseIds">Null on the same terms.</param>
/// <param name="PreconditionIds">Never null: an absent list was resolved against what is stored, because a reconcile needs both lists.</param>
internal sealed record SuiteEdit(
    string Name,
    string? Description,
    IReadOnlyList<string>? TagRules,
    IReadOnlyList<Guid>? CaseIds,
    IReadOnlyList<Guid> PreconditionIds,
    IReadOnlyList<Guid> PostconditionIds)
{
    /// <summary>A folder label is drawn in a rail a few hundred pixels wide; shorter than a case title's 300 for that reason.</summary>
    public const int MaxName = 150;

    /// <summary>A case tag's cap, and it must stay the same number: a rule longer than a tag can be never matches anything.</summary>
    public const int MaxTag = 60;

    public const string NotInThisProject = "That case is not in this project.";
    public const string InlineRefused = "Attach a condition from the library. Inline conditions are not supported yet.";
    public const string ChooseCondition = "Choose a condition.";
    public const string NotOffered = "That condition is not one this project offers.";

    public abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(SuiteEdit Edit) : Outcome;
    }

    /// <summary>One method for a create and a rename: since §98 they have the same rules.</summary>
    /// <param name="liveCaseIds">The project's live case ids, for the explicitly-added arm; a case outside it is a field error, never a silent drop.</param>
    /// <param name="acceptableConditionIds">This project's live library entries, unioned with the ids the suite already attaches.</param>
    /// <param name="storedPreconditionIds">What the suite attaches today: what an absent list resolves to, taken unvalidated.</param>
    public static Outcome Validate(
        SuiteBody request,
        IReadOnlySet<Guid> liveCaseIds,
        IReadOnlySet<Guid> acceptableConditionIds,
        IReadOnlyList<Guid> storedPreconditionIds,
        IReadOnlyList<Guid> storedPostconditionIds)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new FieldErrors();
        var name = ValidName(request.Name, errors);
        var tagRules = NormalizeTagRules(request.TagRules, errors);
        var caseIds = NormalizeCaseIds(request.CaseIds, liveCaseIds, errors);
        var preconditions = NormalizeConditions(request.Preconditions, "preconditions", acceptableConditionIds, storedPreconditionIds, errors);
        var postconditions = NormalizeConditions(request.Postconditions, "postconditions", acceptableConditionIds, storedPostconditionIds, errors);
        return errors.IsEmpty
            ? new Outcome.Valid(new SuiteEdit(name!, TrimToNull(request.Description), tagRules, caseIds, preconditions, postconditions))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>Every condition id the payload names, across both lists: what the caller resolves the live-library half from.</summary>
    public static IReadOnlySet<Guid> ReferencedConditionIds(SuiteBody request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return (request.Preconditions ?? [])
            .Concat(request.Postconditions ?? [])
            .Select(entry => entry?.ConditionId)
            .OfType<Guid>()
            .ToHashSet();
    }

    private static List<Guid> NormalizeConditions(
        IReadOnlyList<ConditionRefBody?>? submitted,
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
                errors.Add(field, InlineRefused);
            }
            else if (entry.ConditionId is not { } conditionId)
            {
                errors.Add(field, ChooseCondition);
            }
            else if (!acceptable.Contains(conditionId))
            {
                // One message for three causes — retired, another project's, or nothing at all: telling them apart would
                // confirm the existence of a condition the caller may not use.
                errors.Add(field, NotOffered);
            }
            else if (!distinct.Contains(conditionId))
            {
                distinct.Add(conditionId);
            }
        }

        return distinct;
    }

    /// <summary>Trimmed, blanks dropped, duplicates collapsed, order kept. A tag nothing carries is accepted: writing the rule first is an ordinary way to work.</summary>
    private static List<string>? NormalizeTagRules(IReadOnlyList<string?>? submitted, FieldErrors errors)
    {
        if (submitted is null)
        {
            return null;
        }

        var distinct = new List<string>();
        foreach (var raw in submitted)
        {
            if (TrimToNull(raw) is not { } tag)
            {
                continue;
            }

            if (tag.Length > MaxTag)
            {
                errors.Add("tagRules", $"Keep each tag under {MaxTag} characters.");
            }
            else if (!distinct.Contains(tag, StringComparer.Ordinal))
            {
                distinct.Add(tag);
            }
        }

        return distinct;
    }

    /// <summary>Bounded to this project's live cases: a sibling project's id satisfies <c>suite_case</c>'s FK and RLS, so nothing else would refuse it.</summary>
    private static List<Guid>? NormalizeCaseIds(IReadOnlyList<Guid?>? submitted, IReadOnlySet<Guid> liveCaseIds, FieldErrors errors)
    {
        if (submitted is null)
        {
            return null;
        }

        var distinct = new List<Guid>();
        foreach (var candidate in submitted)
        {
            if (candidate is not { } caseId)
            {
                continue;
            }

            if (!liveCaseIds.Contains(caseId))
            {
                errors.Add("caseIds", NotInThisProject);
            }
            else if (!distinct.Contains(caseId))
            {
                distinct.Add(caseId);
            }
        }

        return distinct;
    }

    private static string? ValidName(string? raw, FieldErrors errors)
    {
        var name = TrimToNull(raw);
        if (name is null)
        {
            errors.Add("name", "Enter a name.");
        }
        else if (name.Length > MaxName)
        {
            errors.Add("name", $"Keep the name under {MaxName} characters.");
        }

        return name;
    }

    /// <summary>Blank is absent: a description of spaces stored as-is renders as an empty paragraph and reads as data loss.</summary>
    private static string? TrimToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
