using Tcms.Http;

namespace Tcms.Tracker.Releases;

/// <summary>What a stack write refuses of what was submitted, and the sentences it refuses with (plan 036 §2). Pure.</summary>
internal static class StackRules
{
    public const int MaxName = 40;
    public const int MaxTestProcedure = 10_000;

    /// <summary>The name as stored: trimmed, and empty for none sent.</summary>
    public static string NameOf(string? submitted) => submitted?.Trim() ?? string.Empty;

    /// <summary>The first release's version: what was sent, trimmed, else <see cref="NextVersion.First"/>.</summary>
    public static string FirstVersionOf(string? submitted) =>
        string.IsNullOrWhiteSpace(submitted) ? NextVersion.First : ReleaseRules.VersionOf(submitted);

    /// <returns>The field errors of a name that cannot be stored, or null.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>>? NameRefusal(string name)
    {
        if (name.Length == 0)
        {
            return FieldErrors.One("name", "A stack needs a name — Backend, Frontend, Mobile.");
        }

        return name.Length > MaxName ? FieldErrors.One("name", $"A stack name is at most {MaxName} characters.") : null;
    }

    /// <summary>The procedure as stored: trimmed, and null, which is the built-in one, for none or a blank one.</summary>
    public static string? ProcedureOf(string? submitted) => string.IsNullOrWhiteSpace(submitted) ? null : submitted.Trim();

    /// <returns>The field errors of a procedure that cannot be stored, or null.</returns>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>>? ProcedureRefusal(string? procedure) =>
        procedure?.Length > MaxTestProcedure
            ? FieldErrors.One("testProcedure", $"Keep the test procedure to {MaxTestProcedure} characters or fewer.")
            : null;

    /// <summary>Whether another stack of the project holds this name, without regard to case (<c>uq_stack_name</c>).</summary>
    public static bool NameTaken(IEnumerable<(Guid Id, string Name)> stacks, string name, Guid? excluding) =>
        stacks.Any(stack => stack.Id != excluding && string.Equals(stack.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether <paramref name="submitted"/> names every id of <paramref name="active"/> once and nothing else.</summary>
    public static bool IsCompleteOrder(IReadOnlyCollection<Guid> submitted, IReadOnlyCollection<Guid> active) =>
        submitted.Count == active.Count && submitted.ToHashSet().SetEquals(active);

    public static string OrderRefusal(int active) =>
        $"Send every active stack of the project exactly once — the project has {active} — and no archived or unknown one. "
        + "Nothing was moved.";

    /// <summary>
    /// Why the stack cannot be archived, or null when it can: the open release's issue count, else the first cut version.
    /// </summary>
    public static string? InUseDetail(string stackName, int openReleaseIssues, string? cutVersion)
    {
        if (openReleaseIssues > 0)
        {
            var noun = openReleaseIssues == 1 ? "1 issue" : $"{openReleaseIssues} issues";
            return $"The open release of {stackName} holds {noun}. Move them to another release or take them out, then archive.";
        }

        return cutVersion is null
            ? null
            : $"Release {cutVersion} of {stackName} is cut and not closed yet. Archive the stack once it is.";
    }

    /// <summary>Whether a stack can be deleted: no issue ever carried it and its only release is an empty open one.</summary>
    public static bool IsDeletable(bool anIssueCarriedIt, int releases, bool onlyReleaseIsOpenAndEmpty) =>
        !anIssueCarriedIt && (releases == 0 || (releases == 1 && onlyReleaseIsOpenAndEmpty));

    public static string HistoryDetail(string stackName) =>
        $"{stackName} has carried an issue or has a release past its first open one, so deleting it would lose that history. "
        + "Archive it instead: nothing is lost and it leaves the pickers.";
}
