using Tcms.Execution.Plans;
using Tcms.Execution.Runs;

namespace Tcms.Execution.Schedules;

/// <summary>
/// A validated write of one run schedule — the Java <c>RunScheduleEdit</c>. Every error is collected, and the messages are the
/// Java's. An id in the scope that names nothing live is deliberately not an error: a schedule is evaluated over months, and that
/// is a fire's error, not a refused edit. A scope with no arm at all is refused.
/// </summary>
/// <param name="ScopeRequest">The document that is stored, the same shape a run records.</param>
internal sealed record RunScheduleEdit(
    string Name,
    string CronExpression,
    string ZoneId,
    string ScopeRequest,
    Guid? ConfigurationId,
    Guid? AssigneeId,
    bool Enabled)
{
    internal abstract record Outcome
    {
        internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : Outcome;

        internal sealed record Valid(RunScheduleEdit Edit) : Outcome;
    }

    /// <param name="assigneeExists">Whether <c>assigneeId</c> names an active member of the company.</param>
    /// <param name="configurationOk">Whether <c>configurationId</c> names a configuration of this project.</param>
    public static Outcome Validate(RunScheduleBody body, bool assigneeExists, bool configurationOk)
    {
        var errors = new FieldErrors();

        var name = PlanEdit.TrimToNull(body.Name);
        if (name is null)
        {
            errors.Add("name", "Enter a name for this schedule.");
        }
        else if (name.Length > RunEdit.MaxName)
        {
            errors.Add("name", $"Keep the name under {RunEdit.MaxName} characters.");
        }

        var cronExpression = PlanEdit.TrimToNull(body.CronExpression);
        CheckCronExpression(cronExpression, errors);
        var zoneId = PlanEdit.TrimToNull(body.ZoneId);
        CheckZone(zoneId, errors);

        var scope = ScopeOf(body);
        var tags = RunEdit.TagsOf(scope);
        if (tags.Any(tag => tag.Length > RunEdit.MaxTag))
        {
            errors.Add("scope", $"Keep each tag under {RunEdit.MaxTag} characters.");
        }

        if (scope.PlanId is null && RunEdit.Ids(scope.CaseIds).Count == 0 && RunEdit.Ids(scope.SuiteIds).Count == 0 && tags.Count == 0)
        {
            errors.Add("scope", "Choose what this schedule should run — a plan, cases, suites or tags. A schedule that asks "
                + "for nothing can only ever create empty runs.");
        }

        if (body.AssigneeId is not null && !assigneeExists)
        {
            errors.Add("assigneeId", "That person is not a member of this company.");
        }

        if (body.ConfigurationId is not null && !configurationOk)
        {
            errors.Add("configurationId", "That configuration is not in this project.");
        }

        return errors.IsEmpty
            ? new Outcome.Valid(new RunScheduleEdit(
                name!, cronExpression!, zoneId!, RunScopeDocument.Of(scope), body.ConfigurationId, body.AssigneeId,
                body.Enabled != false))
            : new Outcome.Invalid(errors.ToDictionary());
    }

    /// <summary>The scope's arms as a run's, so a schedule and the runs it makes normalise them one way.</summary>
    private static RunWriteBody ScopeOf(RunScheduleBody body) => new(
        Name: null,
        PlanId: body.Scope?.PlanId,
        ConfigurationId: null,
        ReleaseVersion: null,
        ReleaseStack: null,
        BuildNumber: null,
        CommitSha: null,
        Branch: null,
        CaseIds: body.Scope?.CaseIds,
        SuiteIds: body.Scope?.SuiteIds,
        Tags: body.Scope?.Tags,
        AssigneeId: null,
        OverrideApprovalGate: null);

    private static void CheckCronExpression(string? cronExpression, FieldErrors errors)
    {
        if (cronExpression is null)
        {
            errors.Add("cronExpression", "Enter a schedule, for example \"0 0 7 * * MON-FRI\" — every weekday at 07:00.");
        }
        else if (cronExpression.Length > CronSchedule.MaxExpression)
        {
            errors.Add("cronExpression", $"Keep the expression under {CronSchedule.MaxExpression} characters.");
        }
        else if (!CronSchedule.IsExpression(cronExpression))
        {
            errors.Add("cronExpression", "That is not a schedule this server can read. It takes six fields — second, minute, "
                + "hour, day of month, month, day of week — for example \"0 0 7 * * MON-FRI\".");
        }
    }

    private static void CheckZone(string? zoneId, FieldErrors errors)
    {
        if (zoneId is null)
        {
            errors.Add("zoneId", "Choose a time zone. \"Every weekday at 07:00\" is not a time without one.");
        }
        else if (!CronSchedule.IsZone(zoneId))
        {
            errors.Add("zoneId", "That is not a time zone this server knows — use an IANA id such as \"Europe/Sofia\".");
        }
    }
}
