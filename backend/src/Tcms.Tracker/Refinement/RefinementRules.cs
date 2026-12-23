using System.Diagnostics.CodeAnalysis;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Refinement;

/// <summary>
/// The rules of a refinement proposal (plan 048 §2): who can be refined, what a proposed child may be, what of a filing is
/// kept and which needs survive. Pure: the caller reads the facts and hands them in.
/// </summary>
internal static class RefinementRules
{
    public const int MaxSummary = 1_000;
    public const int MaxTitle = 500;
    public const int MaxDescription = 4_000;
    public const int MaxIssueCriteria = 8;
    public const int MaxRoundCriteria = 15;
    public const int MaxRoundIssues = 12;
    public const int MaxQuestions = 10;

    /// <summary>The most items one decision names: a whole round.</summary>
    public const int MaxDecided = MaxRoundCriteria + MaxRoundIssues;

    public const int MaxMaterialDescription = 8_000;
    public const int MaxMaterialComments = 30;
    public const int MaxMaterialCommentText = 2_000;

    /// <summary>Why nothing can be asked, filed or accepted: the first that applies, or null.</summary>
    public static RefinementBlocker? Blocker(bool needsRefinement, bool done, bool frozen)
    {
        if (!needsRefinement)
        {
            return RefinementBlocker.NOT_REFINABLE;
        }

        if (done)
        {
            return RefinementBlocker.DONE;
        }

        return frozen ? RefinementBlocker.RELEASE_FROZEN : null;
    }

    /// <summary>
    /// Whether a child of this type needs a stack, or null when the refined issue takes no such child. A story breaks into
    /// tasks; an epic into story-level types, of which one that is refined itself spans stacks and takes none.
    /// </summary>
    public static bool? ChildNeedsStack(IssueLevel refined, IssueLevel child, bool childNeedsRefinement) => (refined, child) switch
    {
        (IssueLevel.STORY, IssueLevel.TASK) => true,
        (IssueLevel.EPIC, IssueLevel.STORY) => !childNeedsRefinement,
        _ => null,
    };

    /// <summary>What two texts are compared by: trimmed, spaces collapsed, case ignored.</summary>
    public static string TextKey(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
    }

    /// <summary>A need is linked only between two stacks.</summary>
    public static bool NeedSurvives(Guid? needing, Guid? needed) => needing is not null && needed is not null && needing != needed;

    /// <summary>Whether a need of a proposed item still says something: a rejected or superseded one will never be an issue.</summary>
    public static bool StillStands(RefinementItemStatus needed) =>
        needed is RefinementItemStatus.PENDING or RefinementItemStatus.ACCEPTED;

    /// <summary>
    /// The status that stops a decision, the first in the order the items were named: superseded, or decided the other way.
    /// Null when every item waits or was already decided this way.
    /// </summary>
    /// <param name="deciding">What the request makes of them.</param>
    public static RefinementItemStatus? Refusing(IEnumerable<RefinementItemStatus> statuses, RefinementItemStatus deciding)
    {
        ArgumentNullException.ThrowIfNull(statuses);
        foreach (var status in statuses)
        {
            if (status != RefinementItemStatus.PENDING && status != deciding)
            {
                return status;
            }
        }

        return null;
    }

    /// <summary>The filing with its texts trimmed; or the members at fault. A list over a round's size is not a fault.</summary>
    public static bool TryReadFiling(
        RefinementInput? body,
        [NotNullWhen(true)] out FilingContent? content,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        var errors = new FieldErrors();
        if (body is null)
        {
            errors.Add("body", "Send what is proposed.");
        }

        var summary = Trimmed(body?.Summary);
        if (summary?.Length > MaxSummary)
        {
            errors.Add("summary", $"Keep the summary to {MaxSummary} characters or fewer.");
        }

        var questions = (body?.Questions ?? []).Select(Trimmed).OfType<string>().Take(MaxQuestions).ToList();
        var criteria = (body?.Criteria ?? [])
            .Select((text, at) => Required(errors, $"criteria[{at}]", text, "Write the criterion."))
            .ToList();
        var issues = (body?.Issues ?? []).Select((issue, at) => ReadIssue(errors, $"issues[{at}]", issue)).ToList();

        content = errors.IsEmpty ? new FilingContent(summary, questions, criteria, issues) : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>
    /// What a filing stores and what became of each of its items: criteria first, then issues, each in filing order. A skipped
    /// item takes no place in a round.
    /// </summary>
    public static FilingPlan Plan(FilingContent filing, FilingFacts facts)
    {
        ArgumentNullException.ThrowIfNull(filing);
        ArgumentNullException.ThrowIfNull(facts);
        var round = new Round(facts);
        foreach (var criterion in filing.Criteria)
        {
            round.Criterion(criterion);
        }

        foreach (var issue in filing.Issues)
        {
            round.Issue(issue);
        }

        return new FilingPlan(filing.Summary, filing.Questions, round.Linked(), round.Outcomes);
    }

    private static FiledIssue ReadIssue(FieldErrors errors, string at, RefinementIssueInput? issue)
    {
        var typeName = Trimmed(issue?.TypeName);
        if (typeName is null)
        {
            errors.Add($"{at}.typeName", "Name the issue type.");
        }

        var title = Required(errors, $"{at}.title", issue?.Title, "Give the issue a title.");
        var description = Trimmed(issue?.Description);
        if (description?.Length > MaxDescription)
        {
            errors.Add($"{at}.description", $"Keep the description to {MaxDescription} characters or fewer.");
        }

        if (issue?.Criteria?.Count > MaxIssueCriteria)
        {
            errors.Add($"{at}.criteria", $"A proposed issue takes at most {MaxIssueCriteria} acceptance criteria.");
        }

        var criteria = (issue?.Criteria ?? []).Select(Trimmed).OfType<string>().ToList();
        if (criteria.Any(criterion => criterion.Length > MaxTitle))
        {
            errors.Add($"{at}.criteria", $"Keep each criterion to {MaxTitle} characters or fewer.");
        }

        return new FiledIssue(
            Trimmed(issue?.Ref), typeName ?? string.Empty, title, description, Trimmed(issue?.StackName), criteria,
            (issue?.Needs ?? []).Select(Trimmed).OfType<string>().ToList());
    }

    private static string Required(FieldErrors errors, string field, string? sent, string missing)
    {
        var text = Trimmed(sent);
        if (text is null)
        {
            errors.Add(field, missing);
        }
        else if (text.Length > MaxTitle)
        {
            errors.Add(field, $"Keep it to {MaxTitle} characters or fewer.");
        }

        return text ?? string.Empty;
    }

    private static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>One filing while its items are taken in turn.</summary>
    private sealed class Round(FilingFacts facts)
    {
        private readonly HashSet<string> present =
            facts.Criteria.Concat(facts.Children.Select(child => child.Title)).Select(TextKey).ToHashSet(StringComparer.Ordinal);

        private readonly HashSet<(RefinementItemKind, string)> rejected =
            facts.Rejected.Select(item => (item.Kind, TextKey(item.Title))).ToHashSet();

        private readonly HashSet<(RefinementItemKind, string)> seen = [];
        private readonly List<PlannedItem> items = [];
        private readonly Dictionary<string, int> refs = new(StringComparer.Ordinal);
        private readonly List<(int Item, IReadOnlyList<string> Needs)> asked = [];

        public List<RefinementOutcomeItem> Outcomes { get; } = [];

        public void Criterion(string text)
        {
            var skipped = SkippedByText(RefinementItemKind.CRITERION, text, MaxRoundCriteria);
            Answer(RefinementItemKind.CRITERION, text, skipped);
            if (skipped is null)
            {
                items.Add(new PlannedItem(RefinementItemKind.CRITERION, text, null, null, null, [], []));
            }
        }

        public void Issue(FiledIssue issue)
        {
            var skipped = SkippedByPlace(issue, out var type, out var stack)
                ?? SkippedByText(RefinementItemKind.ISSUE, issue.Title, MaxRoundIssues);
            Answer(RefinementItemKind.ISSUE, issue.Title, skipped);
            if (skipped is not null || type is null)
            {
                return;
            }

            if (issue.Ref is not null)
            {
                refs.TryAdd(issue.Ref, items.Count);
            }

            asked.Add((items.Count, issue.Needs));
            items.Add(new PlannedItem(
                RefinementItemKind.ISSUE, issue.Title, issue.Description, type.Id, stack, issue.Criteria, []));
        }

        /// <summary>The items with their needs, resolved once every ref of the filing is known.</summary>
        public IReadOnlyList<PlannedItem> Linked()
        {
            foreach (var (at, needs) in asked)
            {
                items[at] = items[at] with
                {
                    Needs = needs.Select(need => Resolve(items[at].StackId, need)).OfType<PlannedNeed>().Distinct().ToList(),
                };
            }

            return items;
        }

        /// <summary>A ref of this filing wins over a child's key; a name that is neither, or a need no stacks allow, is dropped.</summary>
        private PlannedNeed? Resolve(Guid? needing, string need)
        {
            if (refs.TryGetValue(need, out var item))
            {
                return NeedSurvives(needing, items[item].StackId) ? new PlannedNeed(item, null) : null;
            }

            var child = facts.Children.FirstOrDefault(row => string.Equals(row.Key, need, StringComparison.OrdinalIgnoreCase));
            return child is not null && NeedSurvives(needing, child.StackId) ? new PlannedNeed(null, child.Key) : null;
        }

        private RefinementSkipReason? SkippedByPlace(FiledIssue issue, out ChildType? type, out Guid? stack)
        {
            stack = null;
            type = facts.Types.FirstOrDefault(row => string.Equals(row.Name, issue.TypeName, StringComparison.OrdinalIgnoreCase));
            if (type is null)
            {
                return RefinementSkipReason.TYPE_NOT_ALLOWED;
            }

            if (issue.StackName is not null)
            {
                stack = facts.Stacks
                    .FirstOrDefault(row => string.Equals(row.Name, issue.StackName, StringComparison.OrdinalIgnoreCase))?.Id;
                if (stack is null)
                {
                    return RefinementSkipReason.STACK_UNKNOWN;
                }

                return type.NeedsStack ? null : RefinementSkipReason.STACK_NOT_ALLOWED;
            }

            if (!type.NeedsStack)
            {
                return null;
            }

            if (facts.Stacks.Count > 1)
            {
                return RefinementSkipReason.STACK_REQUIRED;
            }

            stack = facts.Stacks.Count == 1 ? facts.Stacks[0].Id : null;
            return null;
        }

        private RefinementSkipReason? SkippedByText(RefinementItemKind kind, string text, int limit)
        {
            var key = TextKey(text);
            if (present.Contains(key))
            {
                return RefinementSkipReason.EXISTS;
            }

            if (rejected.Contains((kind, key)))
            {
                return RefinementSkipReason.REJECTED_BEFORE;
            }

            if (!seen.Add((kind, key)))
            {
                return RefinementSkipReason.DUPLICATE;
            }

            return items.Count(item => item.Kind == kind) >= limit ? RefinementSkipReason.TOO_MANY : null;
        }

        private void Answer(RefinementItemKind kind, string title, RefinementSkipReason? skipped) =>
            Outcomes.Add(new RefinementOutcomeItem(skipped is null, kind, skipped, title));
    }
}
