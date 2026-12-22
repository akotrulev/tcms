using System.Net;
using Tcms.Http.Contract;
using Tcms.IntegrationTests.Harness;
using Tcms.IntegrationTests.Harness.Dtos;

namespace Tcms.IntegrationTests.Acceptance.Modules;

/// <summary>
/// What one demo company serves through its API: the administrator's switches, directory, clients and invoices, and the
/// lead's own timesheets (the administrator of the second company logs no hours).
/// </summary>
public sealed record ModulesDemoCompany(
    CompanyModules? Modules,
    IReadOnlyList<TimesheetPeriod> Timesheets,
    IReadOnlyList<PersonCapacity> People,
    IReadOnlyList<Client> Clients,
    IReadOnlyList<Invoice> Invoices)
{
    public static async Task<ModulesDemoCompany> ReadAsync(
        ApiClient api, string adminEmail, string leadEmail, string password, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(api);
        var admin = await api.Auth.LoginAsync(
            new LoginRequestDto { Email = adminEmail, Password = password }, HttpStatusCode.OK, cancellationToken);
        var lead = await api.Auth.LoginAsync(
            new LoginRequestDto { Email = leadEmail, Password = password }, HttpStatusCode.OK, cancellationToken);
        var permissions = await api.Me(admin.Token).PermissionsAsync(null, HttpStatusCode.OK, cancellationToken);
        return new ModulesDemoCompany(
            permissions.Modules,
            await api.Timesheets(lead.Token).ListAsync(null, cancellationToken),
            await api.Staffing(admin.Token).PeopleAsync(new DateOnly(2026, 12, 7), new DateOnly(2026, 12, 20), [], null, cancellationToken),
            await api.Crm(admin.Token).ListAsync(cancellationToken),
            await api.Billing(admin.Token).InvoicesAsync(null, cancellationToken));
    }
}
