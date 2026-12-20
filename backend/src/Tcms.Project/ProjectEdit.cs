using System.Text.RegularExpressions;

namespace Tcms.Project;

/// <summary>
/// The validated values of a project create — the Java <c>ProjectEdit</c>. Every field is checked and every error reported
/// in one answer; blanks are trimmed once and read as absent.
/// </summary>
internal sealed partial record ProjectEdit(string Key, string Name, string? Description, Guid? ClientId, string? Color)
{
    public const int MaxName = 200;
    public const int MaxDescription = 2000;

    public static Outcome ValidateCreate(
        ProjectBody body, bool keyAlreadyUsed, bool clientIsUnknown, bool firstManagerIsUnknown)
    {
        ArgumentNullException.ThrowIfNull(body);
        var errors = new FieldErrors();
        var key = TrimToNull(body.Key);
        if (key is null)
        {
            errors.Add("key", "Enter a project key.");
        }
        else if (!KeyPattern().IsMatch(key))
        {
            errors.Add("key", "Use 2–10 upper-case letters or digits, like OLB.");
        }
        else if (keyAlreadyUsed)
        {
            errors.Add("key", TakenKey);
        }

        var name = TrimToNull(body.Name);
        if (name is null)
        {
            errors.Add("name", "Enter a project name.");
        }
        else if (name.Length > MaxName)
        {
            errors.Add("name", $"Keep the name under {MaxName} characters.");
        }

        var description = TrimToNull(body.Description);
        if (description is { Length: > MaxDescription })
        {
            errors.Add("description", $"Keep the description under {MaxDescription} characters.");
        }

        if (body.ClientId is not null && clientIsUnknown)
        {
            errors.Add("clientId", "That client does not exist.");
        }

        if (body.FirstManagerId is not null && firstManagerIsUnknown)
        {
            errors.Add("firstManagerId", "Choose a member of this company.");
        }

        if (body.Color is not null && !Persistence.Project.Colors.Contains(body.Color))
        {
            errors.Add("color", "Choose one of the project colours.");
        }

        return errors.IsEmpty && key is not null && name is not null
            ? new Outcome.Valid(new ProjectEdit(key, name, description, body.ClientId, body.Color))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>The one sentence for a taken key, whether found by the check or by losing the race at the constraint.</summary>
    public const string TakenKey = "Another project in this company already uses that key.";

    internal static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    [GeneratedRegex(@"^[A-Z0-9]{2,10}\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();

    internal abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Valid(ProjectEdit Edit) : Outcome;

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;
    }
}
