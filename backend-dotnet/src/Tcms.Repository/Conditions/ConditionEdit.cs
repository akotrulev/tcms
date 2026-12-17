using Tcms.Http.Contract;

namespace Tcms.Repository.Conditions;

/// <summary>
/// A validated, normalized write to one library condition — everything <c>Condition</c> needs and nothing it has to check (the Java
/// <c>ConditionEdit</c>). Create and edit share one validator on purpose: an edit propagates to every case attaching the entry, so a rule
/// enforced on create and relaxed on edit would let an entry reach, across hundreds of cases, a state the create refused.
/// </summary>
/// <param name="Body">Never empty, and every element non-blank.</param>
internal sealed record ConditionEdit(string Title, ConditionType Type, IReadOnlyList<string> Body)
{
    /// <summary>One line of a narrow typeahead result rather than a sentence on a page: a product rule, since the column is unbounded <c>TEXT</c>.</summary>
    public const int MaxTitle = 150;

    public abstract record Outcome
    {
        private Outcome()
        {
        }

        /// <summary>Field name, as spelled on the contract's <c>ConditionInput</c>, to its messages.</summary>
        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(ConditionEdit Edit) : Outcome;
    }

    /// <summary>
    /// Blank body lines are dropped and an all-blank body is refused: the editor appends an empty row as you type, so a trailing blank is
    /// routine, but a body that was only blank rows is a form nobody filled in. <c>type</c> has no default: <c>BOTH</c> would offer the
    /// entry in both pickers, so a caller who forgot the field would publish a postcondition it was never written to be.
    /// </summary>
    public static Outcome Validate(ConditionBody request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new FieldErrors();

        var title = Cases.CaseEdit.TrimToNull(request.Title);
        if (title is null)
        {
            errors.Add("title", "Enter a title.");
        }
        else if (title.Length > MaxTitle)
        {
            errors.Add("title", $"Keep the title under {MaxTitle} characters.");
        }

        var type = ParseType(request.Type);
        if (type is null)
        {
            errors.Add("type", "Choose whether this is a precondition, a postcondition, or both.");
        }

        var body = (request.Body ?? []).Select(Cases.CaseEdit.TrimToNull).OfType<string>().ToList();
        if (body.Count == 0)
        {
            errors.Add("body", "Add at least one action.");
        }

        return errors.IsEmpty && title is not null && type is { } role
            ? new Outcome.Valid(new ConditionEdit(title, role, body))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>Exactly a wire name; anything else (and anything absent) is null, which <see cref="Validate"/> reports against <c>type</c>.</summary>
    internal static ConditionType? ParseType(string? wire) => wire switch
    {
        "PRE" => ConditionType.PRE,
        "POST" => ConditionType.POST,
        "BOTH" => ConditionType.BOTH,
        _ => null,
    };
}
