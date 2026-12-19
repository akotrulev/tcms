namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The rows the Java staffing tests saved through their repositories (plan 032 Q1): profiles and allocations. The Java
/// <c>StaffingTestBase</c>'s <c>wipeStaffing</c> has no port: each test seeds a company of its own.
/// </summary>
public sealed partial class Seed
{
    /// <summary>A profile of <paramref name="userId"/> contracted for <paramref name="weeklyHours"/> a week.</summary>
    public Task PersonProfileAsync(Guid companyId, Guid userId, decimal weeklyHours, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO person_profile (id, company_id, user_id, weekly_hours, job_title, location)
            VALUES (@id, @company, @user, @hours, 'Engineer', 'Stockholm')
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("user", userId),
            ("hours", weeklyHours));

    /// <summary>Takes <paramref name="userId"/>'s profile away.</summary>
    public Task RemovePersonProfileAsync(Guid companyId, Guid userId, CancellationToken cancellationToken) =>
        InCompanyAsync(companyId, "DELETE FROM person_profile WHERE user_id = @user", cancellationToken, ("user", userId));

    /// <summary><paramref name="percent"/> of <paramref name="personId"/> on <paramref name="projectId"/> over the days given.</summary>
    public Task AllocationAsync(
        Guid companyId, Guid projectId, Guid personId, int percent, DateOnly startsOn, DateOnly endsOn, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            """
            INSERT INTO allocation (id, company_id, project_id, person_id, percent, starts_on, ends_on)
            VALUES (@id, @company, @project, @person, @percent, @starts, @ends)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("project", projectId),
            ("person", personId),
            ("percent", (short)percent),
            ("starts", startsOn),
            ("ends", endsOn));
}
