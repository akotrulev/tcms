namespace Tcms.Execution.Schedules;

/// <summary>
/// A run-schedule create or replace as the caller sent it — the Java <c>RunScheduleWriteRequest</c>. Every member nullable, so
/// that a missing one is a field error and not a bind failure.
/// </summary>
internal sealed record RunScheduleBody(
    string? Name,
    string? CronExpression,
    string? ZoneId,
    RunScheduleScopeBody? Scope,
    Guid? ConfigurationId,
    Guid? AssigneeId,
    bool? Enabled);
