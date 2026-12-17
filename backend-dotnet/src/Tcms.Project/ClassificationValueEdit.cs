using System.Text.RegularExpressions;
using ValueEntity = Tcms.Project.Persistence.ClassificationValue;

namespace Tcms.Project;

/// <summary>
/// The validated values of a classification value write — the Java <c>ClassificationValueEdit</c>. Names are unique among
/// live siblings without case; a parent must be a live value of the same dimension; an edit may not move or re-dimension.
/// </summary>
internal sealed partial record ClassificationValueEdit(string Name, Guid? ParentId, string? Color)
{
    public const int MaxName = 150;

    /// <param name="live">The live values of every dimension that applies to the project.</param>
    public static Outcome ValidateCreate(ClassificationValueBody body, Guid dimensionId, IReadOnlyList<ValueEntity> live)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(live);
        var errors = new FieldErrors();
        var name = ValidName(body, errors);
        var parentId = body.ParentId;
        var parentFound = parentId is null || ValidParent(parentId.Value, dimensionId, live, errors);
        var color = ValidColor(body, errors);
        if (name is not null && parentFound)
        {
            RefuseDuplicate(name, dimensionId, parentId, null, live, errors);
        }

        return Result(errors, name, parentId, color);
    }

    public static Outcome ValidateEdit(ClassificationValueBody body, ValueEntity current, IReadOnlyList<ValueEntity> live)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(live);
        var errors = new FieldErrors();
        var name = ValidName(body, errors);
        var color = ValidColor(body, errors);
        if (body.ParentId is { } parentId && parentId != current.ParentId)
        {
            errors.Add("parentId", "Moving a value is not supported yet. Leave the parent unchanged.");
        }

        if (body.DimensionId is { } dimensionId && dimensionId != current.DimensionId)
        {
            errors.Add("dimensionId", "A value cannot change dimension. Retire it and add a new one.");
        }

        if (name is not null)
        {
            RefuseDuplicate(name, current.DimensionId, current.ParentId, current.Id, live, errors);
        }

        return Result(errors, name, current.ParentId, color);
    }

    private static Outcome Result(FieldErrors errors, string? name, Guid? parentId, string? color) =>
        errors.IsEmpty && name is not null
            ? new Outcome.Valid(new ClassificationValueEdit(name, parentId, color))
            : new Outcome.Invalid(errors.ToDictionary());

    private static string? ValidName(ClassificationValueBody body, FieldErrors errors)
    {
        var name = ProjectEdit.TrimToNull(body.Name);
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

    /// <summary>
    /// One sentence for a parent on another axis, in a sibling project's tree, or nowhere: told apart, the caller would learn
    /// that a guessed id is real somewhere else.
    /// </summary>
    private static bool ValidParent(Guid parentId, Guid dimensionId, IReadOnlyList<ValueEntity> live, FieldErrors errors)
    {
        if (live.Any(candidate => candidate.Id == parentId && candidate.DimensionId == dimensionId))
        {
            return true;
        }

        errors.Add("parentId", "That value is not in this dimension.");
        return false;
    }

    private static string? ValidColor(ClassificationValueBody body, FieldErrors errors)
    {
        var color = ProjectEdit.TrimToNull(body.Color);
        if (color is not null && !ColorPattern().IsMatch(color))
        {
            errors.Add("color", "Use a six-digit hex colour, like #b7791f.");
        }

        return color;
    }

    private static void RefuseDuplicate(
        string name, Guid dimensionId, Guid? parentId, Guid? exclude, IReadOnlyList<ValueEntity> live, FieldErrors errors)
    {
        var taken = live.Any(candidate =>
            candidate.Id != exclude
            && candidate.DimensionId == dimensionId
            && candidate.ParentId == parentId
            && string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (taken)
        {
            errors.Add("name", "Another value here already has that name.");
        }
    }

    [GeneratedRegex(@"^#[0-9a-fA-F]{6}\z", RegexOptions.CultureInvariant)]
    private static partial Regex ColorPattern();

    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Valid(ClassificationValueEdit Edit) : Outcome;

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;
    }
}
