namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The inserts of the Java <c>BillingTestBase</c> (plan 032 Q2): approved fortnights, the hours on them and a client's contact. The base
/// writes time directly because an approved fortnight is four screens away in <c>time</c>, and <c>billing</c> reads only the rows. Its
/// <c>client</c> and <c>attach</c> are <see cref="ClientAsync"/> and <see cref="AttachClientAsync"/>, its <c>issueFact</c> is
/// <see cref="TimeIssueFactAsync"/> (the same columns), and its <c>wipeBilling</c> has no port: each test seeds a company of its own.
/// </summary>
public sealed partial class Seed
{
    /// <summary>One person's fortnight in whatever state the test needs; <c>submitted_at</c> is <c>decided_at</c>, as the Java wrote it.</summary>
    public async Task<Guid> TimesheetPeriodAsync(Guid companyId, BillingPeriodRow period, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(period);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO timesheet_period (id, company_id, person_id, starts_on, ends_on,
                                          state, submitted_at, decided_at, decided_by)
            VALUES (@id, @company, @person, @starts, @ends,
                    @state, CAST(@decided AS timestamptz), CAST(@decided AS timestamptz), CAST(@by AS uuid))
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("person", period.PersonId),
            ("starts", period.StartsOn),
            ("ends", period.EndsOn),
            ("state", period.State),
            ("decided", (object?)period.DecidedAt ?? DBNull.Value),
            ("by", (object?)period.DecidedBy ?? DBNull.Value));
        return id;
    }

    /// <summary>One <c>ISSUE</c>-subject entry: <c>ck_time_entry_subject_shape</c> requires both a subject and a project.</summary>
    public async Task<Guid> IssueEntryAsync(
        Guid companyId, BillingEntryRow entry, Guid projectId, Guid issueId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var id = ids.NewId();
        await InCompanyAsync(
            companyId,
            """
            INSERT INTO time_entry (id, company_id, period_id, person_id, subject_type,
                                    subject_id, project_id, spent_on, hours)
            VALUES (@id, @company, @period, @person, 'ISSUE', @issue, @project, @spent, @hours)
            """,
            cancellationToken,
            ("id", id),
            ("company", companyId),
            ("period", entry.PeriodId),
            ("person", entry.PersonId),
            ("issue", issueId),
            ("project", projectId),
            ("spent", entry.SpentOn),
            ("hours", entry.Hours));
        return id;
    }

    /// <summary>A fortnight with one issue-subject entry on it: the Java classes' <c>approvedHours</c>, in any state.</summary>
    public async Task<Guid> PeriodWithIssueHoursAsync(
        Guid companyId, BillingPeriodRow period, Guid projectId, Guid issueId, DateOnly spentOn, decimal hours, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(period);
        var periodId = await TimesheetPeriodAsync(companyId, period, cancellationToken);
        await IssueEntryAsync(companyId, new BillingEntryRow(periodId, period.PersonId, spentOn, hours), projectId, issueId, cancellationToken);
        return periodId;
    }

    /// <summary>A meeting, leave, training or internal entry: no subject, and therefore no project.</summary>
    public Task NonIssueEntryAsync(Guid companyId, BillingEntryRow entry, string subjectType, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return InCompanyAsync(
            companyId,
            """
            INSERT INTO time_entry (id, company_id, period_id, person_id, subject_type, spent_on, hours)
            VALUES (@id, @company, @period, @person, @type, @spent, @hours)
            """,
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("period", entry.PeriodId),
            ("person", entry.PersonId),
            ("type", subjectType),
            ("spent", entry.SpentOn),
            ("hours", entry.Hours));
    }

    /// <summary>A contact of <paramref name="clientId"/>, so an invoice has a <c>billTo</c> (019 D-u).</summary>
    public Task ClientContactAsync(Guid companyId, Guid clientId, string name, string email, CancellationToken cancellationToken) =>
        InCompanyAsync(
            companyId,
            "INSERT INTO client_contact (id, company_id, client_id, name, email) VALUES (@id, @company, @client, @name, @email)",
            cancellationToken,
            ("id", ids.NewId()),
            ("company", companyId),
            ("client", clientId),
            ("name", name),
            ("email", email));
}
