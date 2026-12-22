using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// Arranges a company's people and module records past the endpoints, so a company with a module off can hold them.
/// It writes no switch: the company comes with the switches its caller gave it.
/// </summary>
/// <param name="seed">The harness's owner-role seeder.</param>
/// <param name="database">The run's database, for the rows the harness seeds no writer for.</param>
/// <param name="ids">The run's id generator.</param>
/// <param name="session">Signs a session for a user in a company.</param>
public sealed class ModulesSeeder(
    Seed seed, DbConnectionFactory database, Tcms.Http.IIdGenerator ids, Func<Guid, Guid, Task<string>> session)
{
    /// <summary>An active company administrator of <paramref name="companyId"/>.</summary>
    public async Task<Guid> AdminAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await seed.CompanyDefaultsAsync(companyId, cancellationToken);
        var admin = await seed.ActiveMemberAsync(companyId, "modules-admin", "Dana Whitfield", cancellationToken);
        await seed.CompanyGrantAsync(companyId, RoleIds.CompanyAdmin, admin, cancellationToken);
        await seed.CompanyReadBaselineAsync(companyId, cancellationToken);
        return admin;
    }

    /// <summary>An active member of <paramref name="companyId"/> holding <paramref name="roleId"/> on <paramref name="projectId"/> only.</summary>
    public async Task<Guid> MemberAsync(Guid companyId, Guid projectId, Guid roleId, CancellationToken cancellationToken)
    {
        var member = await seed.ActiveMemberAsync(companyId, "modules-member", "Marco Ferreira", cancellationToken);
        await seed.ProjectGrantAsync(companyId, roleId, member, projectId, cancellationToken);
        return member;
    }

    public Task<string> SessionAsync(Guid userId, Guid companyId) => session(userId, companyId);

    /// <summary>The bearer <paramref name="caller"/> sends into <paramref name="records"/>' company.</summary>
    public async Task<string> BearerAsync(ModulesCaller caller, ModulesRecords records, CancellationToken cancellationToken)
    {
        switch (caller)
        {
            case ModulesCaller.CompanyAdmin:
                return await session(records.AdminId, records.CompanyId);
            case ModulesCaller.InstanceAdmin:
                return await InstanceAdminSessionAsync(records.CompanyId, cancellationToken);
            case ModulesCaller.ApiToken:
                var secret = SecretMint.ApiToken();
                await seed.ApiTokenAsync(records.CompanyId, records.AdminId, RoleIds.CompanyAdmin, secret, null, cancellationToken);
                return secret.Secret;
            default:
                throw new ArgumentOutOfRangeException(nameof(caller), caller, "Not one of AC6's callers.");
        }
    }

    /// <summary>A session of a new instance administrator with <paramref name="companyId"/> open.</summary>
    public async Task<string> InstanceAdminSessionAsync(Guid companyId, CancellationToken cancellationToken) =>
        await session(await InstanceAdminAsync(cancellationToken), companyId);

    /// <summary>A new instance administrator, with no membership anywhere.</summary>
    public async Task<Guid> InstanceAdminAsync(CancellationToken cancellationToken)
    {
        var operatorId = await seed.LabelledAccountAsync("modules-operator", cancellationToken);
        await seed.InstanceAdminAsync(operatorId, cancellationToken);
        return operatorId;
    }

    /// <summary>
    /// Records in all four modules of <paramref name="companyId"/>: an approved fortnight of 8 h from 3 August 2026, a
    /// 40 h profile allocated at 50 %, client <c>Harbor Co</c> with contact <c>Mia Chen</c> on the project, and a draft invoice.
    /// </summary>
    public async Task<ModulesRecords> RecordsAsync(Guid companyId, Guid adminId, CancellationToken cancellationToken)
    {
        var project = await seed.ProjectAsync(companyId, "MOD", cancellationToken);
        await seed.ProjectDefaultsAsync(companyId, project, cancellationToken);
        var person = await MemberAsync(companyId, project, RoleIds.Member, cancellationToken);

        var client = await seed.ClientAsync(companyId, "Harbor Co", "ACTIVE", cancellationToken);
        await seed.AttachClientAsync(companyId, project, client, cancellationToken);

        var epic = await seed.TimeIssueFactAsync(
            companyId, project, new TimeIssueRow("MOD-2", "Checkout") { TypeLevel = "EPIC" }, cancellationToken);
        var issue = await seed.TimeIssueFactAsync(
            companyId, project, new TimeIssueRow("MOD-1", "Pay by card") { EpicId = epic, EstimateHours = 8 }, cancellationToken);
        var period = await seed.TimesheetPeriodAsync(
            companyId,
            new BillingPeriodRow(person, new DateOnly(2026, 8, 3), new DateOnly(2026, 8, 16), "APPROVED")
            {
                DecidedAt = new DateTimeOffset(2026, 8, 17, 9, 0, 0, TimeSpan.Zero),
                DecidedBy = adminId,
            },
            cancellationToken);
        var entry = await seed.IssueEntryAsync(
            companyId, new BillingEntryRow(period, person, new DateOnly(2026, 8, 4), 8), project, issue, cancellationToken);

        await seed.PersonProfileAsync(companyId, person, 40, cancellationToken);
        await seed.AllocationAsync(
            companyId, project, person, 50, new DateOnly(2026, 8, 3), new DateOnly(2026, 8, 16), cancellationToken);

        var records = new ModulesRecords
        {
            CompanyId = companyId,
            AdminId = adminId,
            ProjectId = project,
            ClientId = client,
            PersonId = person,
            PeriodId = period,
            EntryId = entry,
            ContactId = ids.NewId(),
            SkillId = ids.NewId(),
            AbsenceId = ids.NewId(),
            AllocationId = Guid.Empty,
            RateCardId = ids.NewId(),
            InvoiceId = ids.NewId(),
            ExpenseId = ids.NewId(),
        };

        await using var sql = await SqlSession.SuperuserAsync(database, cancellationToken);
        await sql.ExecuteAsync(
            """
            INSERT INTO client_contact (id, company_id, client_id, name, email) VALUES (@contact, @company, @client, 'Mia Chen', 'mia@harbor.test');
            INSERT INTO skill (id, company_id, name) VALUES (@skill, @company, 'Accessibility');
            INSERT INTO person_skill (company_id, user_id, skill_id) VALUES (@company, @person, @skill);
            INSERT INTO absence (id, company_id, person_id, starts_on, ends_on, kind)
            VALUES (@absence, @company, @person, DATE '2026-09-07', DATE '2026-09-08', 'LEAVE');
            INSERT INTO rate_card (id, company_id, client_id, currency) VALUES (@card, @company, @client, 'EUR');
            INSERT INTO rate_card_entry (id, company_id, rate_card_id, scope, hourly_rate, effective_from)
            VALUES (@rung, @company, @card, 'ALL_ROLES', 90, DATE '2026-01-01');
            INSERT INTO budget (id, company_id, project_id, basis, amount, currency) VALUES (@budget, @company, @project, 'MONEY', 10000, 'EUR');
            INSERT INTO expense (id, company_id, project_id, incurred_on, description, amount, currency)
            VALUES (@expense, @company, @project, DATE '2026-08-05', 'Test devices', 640, 'EUR');
            INSERT INTO invoice (id, company_id, client_id, period_start, period_end, status, currency)
            VALUES (@invoice, @company, @client, DATE '2026-08-01', DATE '2026-08-31', 'DRAFT', 'EUR');
            """,
            cancellationToken,
            ("company", companyId),
            ("contact", records.ContactId),
            ("client", client),
            ("skill", records.SkillId),
            ("person", person),
            ("absence", records.AbsenceId),
            ("card", records.RateCardId),
            ("rung", ids.NewId()),
            ("budget", ids.NewId()),
            ("project", project),
            ("expense", records.ExpenseId),
            ("invoice", records.InvoiceId));
        var allocation = await sql.SingleAsync<Guid>(
            "SELECT id FROM allocation WHERE company_id = @company", cancellationToken, ("company", companyId));
        return records with { AllocationId = allocation };
    }
}
