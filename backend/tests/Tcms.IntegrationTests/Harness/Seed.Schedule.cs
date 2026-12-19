namespace Tcms.IntegrationTests.Harness;

/// <summary>What the run-schedule tests arrange past the API (plan 028 Q5): a slot in the past, and an owner or a project that changed since.</summary>
public sealed partial class Seed
{
    /// <summary>Moves the slot, so a fire finds the schedule due.</summary>
    public Task ScheduleNextFireAtAsync(Guid companyId, Guid scheduleId, DateTimeOffset at, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE run_schedule SET next_fire_at = @at WHERE id = @schedule",
            cancellationToken,
            ("at", at.ToUniversalTime()),
            ("schedule", scheduleId));

    public Task ScheduleDisabledAsync(Guid companyId, Guid scheduleId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId, "UPDATE run_schedule SET enabled = false WHERE id = @schedule", cancellationToken, ("schedule", scheduleId));

    public Task ScheduleLastRunAsync(Guid companyId, Guid scheduleId, Guid runId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE run_schedule SET last_run_id = @run WHERE id = @schedule",
            cancellationToken,
            ("run", runId),
            ("schedule", scheduleId));

    public Task ProjectArchivedAsync(Guid companyId, Guid projectId, bool archived, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE project SET archived_at = CASE WHEN @archived THEN now() END WHERE id = @project",
            cancellationToken,
            ("archived", archived),
            ("project", projectId));

    /// <summary>The user's grant on the project becomes <paramref name="roleId"/>.</summary>
    public Task ProjectRoleChangedAsync(Guid companyId, Guid userId, Guid projectId, Guid roleId, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "UPDATE role_assignment SET role_id = @role WHERE user_id = @user AND project_id = @project",
            cancellationToken,
            ("role", roleId),
            ("user", userId),
            ("project", projectId));
}
