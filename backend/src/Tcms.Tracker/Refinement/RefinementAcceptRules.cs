using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Tcms.Http.Contract;
using Tcms.Tracker.Issues;
using IssueRow = Tcms.Tracker.Persistence.Issue;
using ItemRow = Tcms.Tracker.Persistence.RefinementItem;

namespace Tcms.Tracker.Refinement;

/// <summary>One item of an accept as sent.</summary>
/// <param name="At">Its place in the request, which its field errors name.</param>
/// <param name="StackSent">Whether <c>stackId</c> was among its members: absent keeps the stack, <c>null</c> clears it.</param>
internal sealed record AskedItem(int At, RefinementAcceptItem Sent, bool StackSent);

/// <summary>What a proposed issue may be when it is accepted.</summary>
internal sealed record AcceptFacts(IReadOnlyList<ChildType> Types, IReadOnlyList<ActiveStack> Stacks);

/// <summary>One waiting item as it is to be added or created: the proposal under what the person changed.</summary>
/// <param name="Edited">Whether any of it differs from what was proposed.</param>
internal sealed record AcceptedItem(
    ItemRow Row,
    string Title,
    string? Description,
    Guid? TypeId,
    Guid? StackId,
    IReadOnlyList<string> Criteria,
    IReadOnlyList<StoredNeed> Needs,
    bool Edited)
{
    /// <summary>Whether it is added to the refined issue's checklist rather than created under it.</summary>
    public bool IsCriterion => Row.Kind == nameof(RefinementItemKind.CRITERION);
}

/// <summary>The rules of accepting (plan 048). Pure: the caller reads the rows and hands them in.</summary>
internal static class RefinementAcceptRules
{
    /// <summary>
    /// The items the request names, each once and at its first place; or the members at fault. The limit counts repeats.
    /// </summary>
    public static bool TryReadRequest(
        JsonElement body,
        RefinementAcceptInput input,
        [NotNullWhen(true)] out IReadOnlyList<AskedItem>? asked,
        [NotNullWhen(false)] out IReadOnlyDictionary<string, IReadOnlyList<string>>? refused)
    {
        ArgumentNullException.ThrowIfNull(input);
        asked = null;
        if (input.Items is not { Count: >= 1 and <= RefinementRules.MaxDecided } items)
        {
            refused = FieldErrors.One("items", $"Name between 1 and {RefinementRules.MaxDecided} items.");
            return false;
        }

        var errors = new FieldErrors();
        var sent = Member(body, "items").EnumerateArray().ToList();
        var read = new List<AskedItem>();
        for (var at = 0; at < items.Count; at++)
        {
            if (items[at] is not { } item)
            {
                errors.Add($"items[{at}]", "Name an item to accept.");
            }
            else if (read.All(one => one.Sent.ItemId != item.ItemId))
            {
                read.Add(new AskedItem(at, item, Member(sent[at], "stackId").ValueKind != JsonValueKind.Undefined));
            }
        }

        asked = errors.IsEmpty ? read : null;
        refused = errors.IsEmpty ? null : errors.ToDictionary();
        return errors.IsEmpty;
    }

    /// <summary>
    /// The item as it is to be written. What cannot be written is added to <paramref name="errors"/> under
    /// <c>items[n].field</c>, and the answer is then not to be used.
    /// </summary>
    public static AcceptedItem Resolve(ItemRow row, AskedItem asked, AcceptFacts facts, FieldErrors errors)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(asked);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(errors);
        var at = $"items[{asked.At}]";
        var title = Title(at, asked.Sent.Title ?? row.Title, errors);
        return row.Kind == nameof(RefinementItemKind.CRITERION)
            ? new AcceptedItem(row, title, null, null, null, [], [], title != row.Title)
            : Issue(at, title, row, asked, facts, errors);
    }

    /// <summary>
    /// The needs to add once the request's issues exist: every need of an accepted item with an issue at both ends, at least one
    /// of them new, that F9 allows. A need it refuses is left out. An older pair is not linked again, so one a person removed
    /// stays removed.
    /// </summary>
    /// <param name="items">Every item of the refined issue, as it now stands.</param>
    /// <param name="issues">The live issues an end can be: the refined issue's children and what accepting created, by id.</param>
    /// <param name="parentId">The refined issue, whose children a need may name by key.</param>
    /// <param name="created">The issues this request created.</param>
    public static IReadOnlyList<(IssueRow Needing, IssueRow Needed)> Links(
        IReadOnlyList<ItemRow> items,
        IReadOnlyDictionary<Guid, IssueRow> issues,
        Guid parentId,
        IReadOnlySet<Guid> created)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(created);
        var issueOfItem = items
            .Where(item => item.CreatedIssueId is not null)
            .ToDictionary(item => item.Id, item => item.CreatedIssueId.GetValueOrDefault());
        var children = issues.Values
            .Where(issue => issue.ParentId == parentId)
            .ToDictionary(issue => issue.IssueKey, StringComparer.OrdinalIgnoreCase);
        var links = new List<(IssueRow Needing, IssueRow Needed)>();
        foreach (var item in items)
        {
            if (item.CreatedIssueId is not { } own || issues.GetValueOrDefault(own) is not { } needing)
            {
                continue;
            }

            foreach (var need in RefinementColumns.Needs(item.Needs))
            {
                var needed = need.ItemId is { } other
                    ? issues.GetValueOrDefault(issueOfItem.GetValueOrDefault(other))
                    : children.GetValueOrDefault(need.IssueKey ?? string.Empty);
                if (needed is not null
                    && (created.Contains(needing.Id) || created.Contains(needed.Id))
                    && IssueNeedService.Refusal(needing, needed) is null)
                {
                    links.Add((needing, needed));
                }
            }
        }

        return links.DistinctBy(link => (link.Needing.Id, link.Needed.Id)).ToList();
    }

    private static AcceptedItem Issue(
        string at, string title, ItemRow row, AskedItem asked, AcceptFacts facts, FieldErrors errors)
    {
        var sent = asked.Sent;
        var description = sent.Description is null ? row.Description : Trimmed(sent.Description);
        if (description?.Length > RefinementRules.MaxDescription)
        {
            errors.Add($"{at}.description", $"Keep the description to {RefinementRules.MaxDescription} characters or fewer.");
        }

        var typeId = sent.TypeId ?? row.TypeId;
        var type = facts.Types.FirstOrDefault(one => one.Id == typeId);
        if (type is null)
        {
            errors.Add($"{at}.typeId", "This issue takes no child of that type.");
        }

        var stackId = type is null ? null : Stack(at, row, asked, type, facts, errors);
        var criteria = Criteria(at, sent.Criteria ?? RefinementColumns.Texts(row.Criteria), errors);
        var proposed = RefinementColumns.Needs(row.Needs);
        var needs = Kept(at, proposed, sent.Needs, errors);
        var edited = title != row.Title
            || description != row.Description
            || typeId != row.TypeId
            || stackId != row.StackId
            || !criteria.SequenceEqual(RefinementColumns.Texts(row.Criteria))
            || needs.Count != proposed.Count;
        return new AcceptedItem(row, title, description, typeId, stackId, criteria, needs, edited);
    }

    private static string Title(string at, string sent, FieldErrors errors)
    {
        var title = sent.Trim();
        if (title.Length == 0)
        {
            errors.Add($"{at}.title", "Give it a title.");
        }
        else if (title.Length > RefinementRules.MaxTitle)
        {
            errors.Add($"{at}.title", $"Keep it to {RefinementRules.MaxTitle} characters or fewer.");
        }

        return title;
    }

    /// <summary>A type that takes no stack drops the proposed one; a stack sent with it is refused.</summary>
    private static Guid? Stack(string at, ItemRow row, AskedItem asked, ChildType type, AcceptFacts facts, FieldErrors errors)
    {
        var stackId = asked.StackSent ? asked.Sent.StackId : row.StackId;
        if (!type.NeedsStack)
        {
            if (asked.Sent.StackId is not null)
            {
                errors.Add($"{at}.stackId", $"A {type.Name} takes no stack.");
            }

            return null;
        }

        if (stackId is { } chosen && facts.Stacks.All(stack => stack.Id != chosen))
        {
            errors.Add($"{at}.stackId", "Choose one of this project's active stacks, or none.");
        }

        return stackId;
    }

    private static List<string> Criteria(string at, IReadOnlyList<string> sent, FieldErrors errors)
    {
        if (sent.Count > RefinementRules.MaxIssueCriteria)
        {
            errors.Add($"{at}.criteria", $"An issue takes at most {RefinementRules.MaxIssueCriteria} acceptance criteria here.");
        }

        var criteria = sent.Select(Trimmed).OfType<string>().ToList();
        if (criteria.Any(criterion => criterion.Length > RefinementRules.MaxTitle))
        {
            errors.Add($"{at}.criteria", $"Keep each criterion to {RefinementRules.MaxTitle} characters or fewer.");
        }

        return criteria;
    }

    /// <summary>The proposed needs the person kept: the list only takes away, and a need that was not proposed adds nothing.</summary>
    private static IReadOnlyList<StoredNeed> Kept(
        string at, IReadOnlyList<StoredNeed> proposed, IReadOnlyList<RefinementNeedInput>? sent, FieldErrors errors)
    {
        if (sent is null)
        {
            return proposed;
        }

        if (sent.Any(need => need is null || need.ItemId is null == need.IssueKey is null))
        {
            errors.Add($"{at}.needs", "Name each need by itemId or by issueKey, one of the two.");
            return proposed;
        }

        return proposed
            .Where(need => sent.Any(kept => need.ItemId is null
                ? string.Equals(kept.IssueKey, need.IssueKey, StringComparison.OrdinalIgnoreCase)
                : kept.ItemId == need.ItemId))
            .ToList();
    }

    private static string? Trimmed(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>A member by name in any case, as the binder reads it; undefined when the body has none.</summary>
    private static JsonElement Member(JsonElement holder, string name) =>
        holder.ValueKind == JsonValueKind.Object
            ? holder.EnumerateObject()
                .LastOrDefault(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase)).Value
            : default;
}
