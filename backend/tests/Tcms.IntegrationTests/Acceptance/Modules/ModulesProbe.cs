using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>What a company's row and audit trail hold, read as the superuser. It reads switches and never writes one.</summary>
public sealed class ModulesProbe(DbConnectionFactory database)
{
    /// <summary>The four stored switches as <c>t,t,f,f</c>: Time, Staffing, Clients, Billing.</summary>
    public async Task<string> SwitchesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var sql = await SqlSession.SuperuserAsync(database, cancellationToken);
        return await sql.SingleAsync<string>(
            "SELECT concat_ws(',', time_enabled, staffing_enabled, clients_enabled, billing_enabled) FROM company WHERE id = @id",
            cancellationToken,
            ("id", companyId));
    }

    public async Task<long> ModuleChangesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        await using var sql = await SqlSession.SuperuserAsync(database, cancellationToken);
        return await sql.SingleAsync<long>(
            "SELECT count(*) FROM audit_event WHERE company_id = @id AND action = 'company.modules_changed'",
            cancellationToken,
            ("id", companyId));
    }
}
