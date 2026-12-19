using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Issues;

/// <summary>
/// An issue's validated fields, and the depth rule that makes Epic, Story and Task mean anything — the Java <c>IssueEdit</c>. Pure:
/// the caller resolves the two type rows and hands them in. The rule compares levels and never a type's name, so a new type is a row.
/// </summary>
internal sealed record IssueEdit(
    string Title,
    string? Description,
    IReadOnlyList<AcceptanceCriteria> AcceptanceCriteria,
    Priority Priority,
    double? EstimateHours,
    DateOnly? StartDate,
    DateOnly? TargetDate,
    DateOnly? DueDate,
    Guid? AssigneeId,
    Guid? ReleaseId)
{
    private const int MaxTitle = 500;

    public abstract record Outcome
    {
        private Outcome()
        {
        }

        public sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        public sealed record Valid(IssueEdit Edit) : Outcome;
    }

    /// <param name="type">The row the request's <c>typeId</c> resolved to, or null: a form's bad id, not a 404.</param>
    /// <param name="parentType">The type of the issue <c>parentKey</c> names, or null when it names nothing or none was sent.</param>
    public static Outcome ValidateCreate(IssueBody request, IssueTypeRow? type, IssueTypeRow? parentType, IIdGenerator ids)
    {
        ArgumentNullException.ThrowIfNull(request);
        var errors = new FieldErrors();
        if (type is null)
        {
            errors.Add("typeId", "Choose an issue type from this project's own set.");
        }

        var draft = new IssueEdit(
            request.Title ?? string.Empty,
            request.Description,
            CriteriaColumn.Numbered((request.AcceptanceCriteria ?? []).Select(text => (text, false)), ids),
            request.Priority ?? Priority.MEDIUM,
            request.EstimateHours,
            request.StartDate,
            request.TargetDate,
            request.DueDate,
            request.AssigneeId,
            request.ReleaseId);
        return Check(errors, draft, type, request.ParentKey, parentType);
    }

    /// <summary>The PATCH, over the stored values with the sent fields already overlaid by the caller.</summary>
    public static Outcome ValidateUpdate(IssueEdit merged, IssueTypeRow type, string? parentKey, IssueTypeRow? parentType)
    {
        ArgumentNullException.ThrowIfNull(merged);
        ArgumentNullException.ThrowIfNull(type);
        return Check(new FieldErrors(), merged, type, parentKey, parentType);
    }

    private static Outcome Check(
        FieldErrors errors, IssueEdit draft, IssueTypeRow? type, string? parentKey, IssueTypeRow? parentType)
    {
        var title = draft.Title.Trim();
        CheckTitle(errors, title);
        if (draft.EstimateHours < 0)
        {
            errors.Add("estimateHours", "An estimate is in hours and cannot be negative.");
        }

        if (type is not null)
        {
            CheckParent(errors, type, parentKey, parentType);
            CheckDates(errors, type, draft.StartDate, draft.TargetDate);
        }

        return errors.IsEmpty
            ? new Outcome.Valid(draft with
            {
                Title = title,
                Description = string.IsNullOrWhiteSpace(draft.Description) ? null : draft.Description.Trim(),
            })
            : new Outcome.Invalid(errors.ToDictionary());
    }

    private static void CheckTitle(FieldErrors errors, string title)
    {
        if (title.Length == 0)
        {
            errors.Add("title", "Give the issue a title.");
        }
        else if (title.Length > MaxTitle)
        {
            errors.Add("title", $"A title is at most {MaxTitle} characters; this one is {title.Length}.");
        }
    }

    /// <summary>A story-level type with no parent is valid: requiring an epic would force a junk epic per stray bug.</summary>
    private static void CheckParent(FieldErrors errors, IssueTypeRow type, string? parentKey, IssueTypeRow? parentType)
    {
        if (type.Level == IssueLevel.EPIC && parentKey is not null)
        {
            errors.Add("parentKey", "An Epic is top level and cannot sit under anything.");
        }
        else if (type.Level == IssueLevel.TASK && parentKey is null)
        {
            errors.Add("parentKey", $"A {type.Name} needs a story-level parent — it is a breakdown of something. For work that "
                + "stands on its own, use the story-level Task type instead.");
        }
        else if (parentKey is not null && parentType is null)
        {
            errors.Add("parentKey", $"No issue in this project has the key {parentKey}.");
        }
        else if (parentType is not null && (int)parentType.Level != (int)type.Level - 1)
        {
            errors.Add("parentKey", $"A {type.Name} may only sit under a type one level above it, and {parentKey} is a "
                + $"{parentType.Name}.");
        }
    }

    /// <summary>The two epic-only dates, refused elsewhere rather than stored where no screen renders them.</summary>
    private static void CheckDates(FieldErrors errors, IssueTypeRow type, DateOnly? start, DateOnly? target)
    {
        if (type.Level == IssueLevel.EPIC)
        {
            if (target < start)
            {
                errors.Add("targetDate", "The target date is before the start date.");
            }

            return;
        }

        if (start is not null)
        {
            errors.Add("startDate", $"Only an Epic has a start date — a {type.Name} has a due date.");
        }

        if (target is not null)
        {
            errors.Add("targetDate", $"Only an Epic has a target date — a {type.Name} has a due date.");
        }
    }
}
