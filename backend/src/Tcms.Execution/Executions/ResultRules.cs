namespace Tcms.Execution.Executions;

/// <summary>What a verdict must satisfy before it is recorded — the Java <c>ExecutionService.validate</c>.</summary>
internal static class ResultRules
{
    /// <summary>The contract serves <c>durationMs</c> as a 32-bit integer: a longer one would be stored and never readable.</summary>
    public const long MaxDurationMs = int.MaxValue;

    /// <summary>
    /// Every fault at once, except that a missing status answers alone. <paramref name="statuses"/> is the project's own
    /// vocabulary and <paramref name="pinnedStepIds"/> the steps of the version the run pinned.
    /// </summary>
    public static FieldErrors Validate(
        ExecutionResultBody body, IReadOnlySet<Guid> statuses, IReadOnlySet<Guid> pinnedStepIds)
    {
        var errors = new FieldErrors();
        if (body.StatusId is not { } statusId)
        {
            errors.Add("statusId", "Choose a result.");
            return errors;
        }

        if (!statuses.Contains(statusId))
        {
            errors.Add("statusId", "That result status is not one this project uses.");
        }

        foreach (var step in body.StepResults ?? [])
        {
            if (step?.StepId is not { } stepId)
            {
                errors.Add("stepResults", "A step result is missing its stepId.");
            }
            else if (!pinnedStepIds.Contains(stepId))
            {
                errors.Add("stepResults", $"Step {stepId:D} is not part of the version this run pinned.");
            }
            else if (step.StatusId is { } stepStatus && !statuses.Contains(stepStatus))
            {
                errors.Add("stepResults", $"Step {stepId:D} names a result status this project does not use.");
            }
        }

        if (body.DurationMs < 0)
        {
            errors.Add("durationMs", "A duration cannot be negative.");
        }
        else if (body.DurationMs > MaxDurationMs)
        {
            errors.Add("durationMs", $"A duration cannot be longer than {MaxDurationMs} milliseconds.");
        }

        return errors;
    }
}
