namespace Tcms.Execution.Executions;

/// <summary>
/// The shape of a bulk assignment and where each row lands — the pure half of the Java <c>ExecutionBulkAssignService</c>. A bad
/// person refuses the whole act; a bad row is only skipped, which is the service's.
/// </summary>
internal static class BulkAssignRules
{
    public const string Assign = "ASSIGN";
    public const string Distribute = "DISTRIBUTE";

    private const int MaxSelection = 500;
    private const int MaxAssignees = 50;

    /// <summary>The people whose membership <see cref="Validate"/> will ask about; none past the cap, which is refused unread.</summary>
    public static IReadOnlyList<Guid> Candidates(BulkAssignBody body)
    {
        if (body.Action == Assign)
        {
            return body.Payload?.AssigneeId is { } one ? [one] : [];
        }

        var listed = body.Action == Distribute ? Distinct(body.Payload?.AssigneeIds) : [];
        return listed.Count > MaxAssignees ? [] : listed;
    }

    public static FieldErrors Validate(BulkAssignBody body, IReadOnlySet<Guid> activeMembers)
    {
        var errors = new FieldErrors();
        if (body.ExecutionIds is not { Count: > 0 })
        {
            errors.Add("executionIds", "Select at least one row of the checklist.");
        }
        else if (Distinct(body.ExecutionIds).Count > MaxSelection)
        {
            errors.Add("executionIds", $"Assign at most {MaxSelection} rows at a time.");
        }

        switch (body.Action)
        {
            case null:
                errors.Add("action", "Choose whether to assign or to distribute.");
                break;
            case Assign:
                ValidateAssign(body.Payload, activeMembers, errors);
                break;
            case Distribute:
                ValidateDistribute(body.Payload, activeMembers, errors);
                break;
            default:
                errors.Add("action", "Unknown action.");
                break;
        }

        return errors;
    }

    /// <summary>
    /// Where each of <paramref name="ordered"/> goes, for a body <see cref="Validate"/> passed. A distribution deals the rows
    /// round-robin over the people in the caller's order; an assignment sends every row to the one person, or to nobody.
    /// </summary>
    public static IReadOnlyDictionary<Guid, Guid?> Destinations(IReadOnlyList<Guid> ordered, BulkAssignBody body)
    {
        if (body.Action != Distribute)
        {
            return ordered.ToDictionary(id => id, _ => body.Payload?.AssigneeId);
        }

        var people = Distinct(body.Payload?.AssigneeIds);
        return ordered.Select((id, index) => (id, person: people[index % people.Count]))
            .ToDictionary(row => row.id, row => (Guid?)row.person);
    }

    /// <summary>The ids once each, in the order first listed.</summary>
    public static IReadOnlyList<Guid> Distinct(IReadOnlyList<Guid>? ids) => [.. (ids ?? []).Distinct()];

    private static void ValidateAssign(BulkAssignPayloadBody? payload, IReadOnlySet<Guid> activeMembers, FieldErrors errors)
    {
        if (payload?.AssigneeIds is not null)
        {
            errors.Add("payload.assigneeIds", "A list of people is only meaningful when distributing.");
        }

        if (payload?.AssigneeId is { } assignee && !activeMembers.Contains(assignee))
        {
            errors.Add("payload.assigneeId", "That person is not a member of this company.");
        }
    }

    private static void ValidateDistribute(BulkAssignPayloadBody? payload, IReadOnlySet<Guid> activeMembers, FieldErrors errors)
    {
        if (payload?.AssigneeId is not null)
        {
            errors.Add("payload.assigneeId", "Distributing takes a list of people, not one.");
        }

        var people = Distinct(payload?.AssigneeIds);
        if (people.Count == 0)
        {
            errors.Add("payload.assigneeIds", "Choose at least one person.");
        }
        else if (people.Count > MaxAssignees)
        {
            errors.Add("payload.assigneeIds", $"Distribute across at most {MaxAssignees} people.");
        }
        else if (people.Where(id => !activeMembers.Contains(id)).ToList() is { Count: > 0 } strangers)
        {
            errors.Add(
                "payload.assigneeIds",
                $"These people are not members of this company: {string.Join(", ", strangers.Select(id => id.ToString("D")))}");
        }
    }
}
