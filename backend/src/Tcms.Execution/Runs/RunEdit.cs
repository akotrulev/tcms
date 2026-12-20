using System.Text.RegularExpressions;
using Tcms.Execution.Plans;

namespace Tcms.Execution.Runs;

/// <summary>
/// A validated create of one run, with the resolved case set it will materialise — the Java <c>RunEdit</c>. The messages are the
/// Java's. Unlike a plan, a run with nothing to execute is refused: an empty one renders as finished.
/// </summary>
internal sealed partial record RunEdit(
    string Name,
    Guid? PlanId,
    string? ReleaseVersion,
    string? ReleaseStack,
    string? BuildNumber,
    string? CommitSha,
    string? Branch,
    Guid? AssigneeId,
    IReadOnlyList<Guid> CaseIds)
{
    public const int MaxName = 200;
    public const int MaxRelease = 100;
    public const int MaxStack = 40;
    public const int MaxBranch = 255;
    public const int MaxTag = 60;

    /// <summary>One create holds the company's key sequence while it inserts, so its size is bounded.</summary>
    public const int MaxExecutions = 5000;

    internal abstract record Outcome
    {
        internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        internal sealed record Valid(RunEdit Edit) : Outcome;
    }

    /// <summary>The ids a scope arm names, deduped in the order sent.</summary>
    public static IReadOnlyList<Guid> Ids(IReadOnlyList<Guid?>? ids) => ids is null ? [] : [.. ids.OfType<Guid>().Distinct()];

    /// <summary>Trimmed, blanks dropped, duplicates collapsed: the tags that are queried are the tags that are checked.</summary>
    public static IReadOnlyList<string> TagsOf(RunWriteBody request) =>
        [.. (request.Tags ?? []).Select(PlanEdit.TrimToNull).OfType<string>().Distinct(StringComparer.Ordinal)];

    /// <param name="planExists">Whether <c>planId</c> names a live plan of this project.</param>
    /// <param name="liveCaseIds">Of the requested <c>caseIds</c>, those naming a live case here.</param>
    /// <param name="liveSuiteIds">Of the requested <c>suiteIds</c>, those naming a live suite here.</param>
    /// <param name="resolved">The case set the run would cover, in the order it will be materialised.</param>
    /// <param name="assigneeExists">Whether <c>assigneeId</c> names an active member of the company.</param>
    /// <param name="pinnable">Of <paramref name="resolved"/>, those with a current version to pin.</param>
    public static Outcome Validate(
        RunWriteBody request,
        bool planExists,
        IReadOnlySet<Guid> liveCaseIds,
        IReadOnlySet<Guid> liveSuiteIds,
        IReadOnlyList<Guid> resolved,
        bool assigneeExists,
        IReadOnlyCollection<Guid> pinnable)
    {
        var errors = new FieldErrors();

        var name = PlanEdit.TrimToNull(request.Name);
        if (name is null)
        {
            errors.Add("name", "Enter a run name.");
        }
        else if (name.Length > MaxName)
        {
            errors.Add("name", $"Keep the name under {MaxName} characters.");
        }

        if (request.PlanId is not null && !planExists)
        {
            errors.Add("planId", "That plan is not in this project any more.");
        }

        var releaseVersion = Bounded(request.ReleaseVersion, "releaseVersion", MaxRelease, "the release version", errors);
        var releaseStack = Bounded(request.ReleaseStack, "releaseStack", MaxStack, "the stack name", errors);
        var buildNumber = Bounded(request.BuildNumber, "buildNumber", MaxRelease, "the build number", errors);
        var commitSha = PlanEdit.TrimToNull(request.CommitSha);
        if (commitSha is not null && !GitObjectName().IsMatch(commitSha))
        {
            errors.Add("commitSha", "That is not a commit id — 7 to 40 hexadecimal characters. A branch or tag name moves; "
                + "record it as the branch instead.");
        }

        var branch = Bounded(request.Branch, "branch", MaxBranch, "the branch name", errors);

        if (request.AssigneeId is not null && !assigneeExists)
        {
            errors.Add("assigneeId", "That person is not a member of this company.");
        }

        if (!Ids(request.CaseIds).All(liveCaseIds.Contains))
        {
            errors.Add("caseIds", "One of the selected cases is not in this project any more.");
        }

        if (!Ids(request.SuiteIds).All(liveSuiteIds.Contains))
        {
            errors.Add("suiteIds", "One of the selected suites is not in this project any more.");
        }

        if (TagsOf(request).Any(tag => tag.Length > MaxTag))
        {
            errors.Add("tags", $"Keep each tag under {MaxTag} characters.");
        }

        if (ScopeRefusal(resolved, pinnable) is { } refusal)
        {
            foreach (var field in ScopeFields(request))
            {
                errors.Add(field, refusal);
            }
        }

        return errors.IsEmpty
            ? new Outcome.Valid(new RunEdit(
                name!, request.PlanId, releaseVersion, releaseStack, buildNumber, commitSha, branch, request.AssigneeId, resolved))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    private static string? Bounded(string? submitted, string field, int max, string what, FieldErrors errors)
    {
        var text = PlanEdit.TrimToNull(submitted);
        if (text?.Length > max)
        {
            errors.Add(field, $"Keep {what} under {max} characters.");
        }

        return text;
    }

    /// <summary>Why the resolved set cannot be a run, or null when it can.</summary>
    private static string? ScopeRefusal(IReadOnlyList<Guid> resolved, IReadOnlyCollection<Guid> pinnable)
    {
        if (resolved.Count == 0)
        {
            return "This run would have nothing to execute. Choose cases, suites or tags that match something, or a plan "
                + "whose scope still has some.";
        }

        if (resolved.Count > MaxExecutions)
        {
            return $"A run covers at most {MaxExecutions} cases. Split it, or narrow the scope.";
        }

        return resolved.All(pinnable.ToHashSet().Contains)
            ? null
            : "Some of these cases have no saved version yet, so a run cannot record which version it tested. Open and save "
                + "them first.";
    }

    /// <summary>
    /// Where a refusal about the scope belongs: every arm the caller used, else <c>planId</c> when they named only a plan, else
    /// <c>caseIds</c>.
    /// </summary>
    private static List<string> ScopeFields(RunWriteBody request)
    {
        var fields = new List<string>(3);
        if (Ids(request.CaseIds).Count > 0)
        {
            fields.Add("caseIds");
        }

        if (Ids(request.SuiteIds).Count > 0)
        {
            fields.Add("suiteIds");
        }

        if (TagsOf(request).Count > 0)
        {
            fields.Add("tags");
        }

        if (fields.Count == 0)
        {
            fields.Add(request.PlanId is null ? "caseIds" : "planId");
        }

        return fields;
    }

    /// <summary>An abbreviated sha through a full SHA-1; the same rule as <c>documentation</c>'s, spelled here.</summary>
    [GeneratedRegex(@"^[0-9a-fA-F]{7,40}\z", RegexOptions.CultureInvariant)]
    private static partial Regex GitObjectName();
}
