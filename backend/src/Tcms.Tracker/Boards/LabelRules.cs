using Tcms.Http.Contract;

namespace Tcms.Tracker.Boards;

/// <summary>The field rules of a label — the Java <c>LabelService#validate</c>.</summary>
internal static class LabelRules
{
    public const int MaxName = 32;

    /// <summary>
    /// A source system's label as this product stores it: trimmed, and cut to <see cref="MaxName"/> rather than refused,
    /// because a long label is no reason to fail a whole import.
    /// </summary>
    public static string ImportedName(string name)
    {
        var trimmed = name.Trim();
        return trimmed.Length > MaxName ? trimmed[..MaxName] : trimmed;
    }

    /// <summary>The first field the caller has to fix, or null.</summary>
    public static LabelOutcome.Invalid? Refusal(LabelInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
        {
            return new(FieldErrors.One("name", "A label needs a name — it is the whole of what a chip on a card says."));
        }

        if (input.Name.Trim().Length > MaxName)
        {
            return new(FieldErrors.One(
                "name",
                $"A label name is at most {MaxName} characters. Longer than that and the chip wraps over the card face it is "
                + "meant to be scanned from."));
        }

        return string.IsNullOrWhiteSpace(input.Color)
            ? new(FieldErrors.One("color", "Name one of the palette's label tokens — label-1 to label-10."))
            : null;
    }

    /// <summary>
    /// Whether another of the project's labels has the name, without regard to case as <c>uq_issue_label_name</c> is — so the
    /// caller gets a sentence and not a constraint name. <paramref name="excluding"/> is the label being renamed.
    /// </summary>
    public static bool Taken(IEnumerable<(Guid Id, string Name)> labels, string name, Guid? excluding) =>
        labels.Any(label => label.Id != excluding && string.Equals(label.Name, name, StringComparison.OrdinalIgnoreCase));
}
