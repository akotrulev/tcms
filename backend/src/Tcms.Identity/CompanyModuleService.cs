using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Telemetry;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;
using AuditEventEntity = Tcms.Tenancy.Persistence.AuditEvent;

namespace Tcms.Identity;

/// <summary>
/// Saving the company's module switches (plan 050). The company is the session's. The row and its audit event commit
/// together, and a save equal to what is stored writes neither. Who may save is the route's <c>company:settings</c>.
/// </summary>
internal sealed partial class CompanyModuleService(
    TcmsDbContext db,
    ICompanyContext companyContext,
    ITokenContext token,
    TimeProvider time,
    IIdGenerator ids,
    ILogger<CompanyModuleService> logger)
{
    private const string Required = "Say whether this module is switched on: true or false.";
    private const string BillingNeeds = "Billing needs Time and Clients switched on.";

    public async Task<CompanyModulesSave> SaveAsync(Guid userId, CompanyModulesBody body, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (companyContext.CompanyId is not { } companyId)
        {
            return new CompanyModulesSave.NoCompany();
        }

        using var activity = IdentityTelemetry.Source.StartActivity(IdentityTelemetry.SetModulesSpan);
        activity?.SetTag(TelemetryAttributes.CompanyId, companyId);
        activity?.SetTag(TelemetryAttributes.UserId, userId);
        var errors = Errors(body);
        if (errors.Count > 0)
        {
            activity?.SetTag(TelemetryAttributes.Outcome, "invalid");
            return new CompanyModulesSave.Invalid(errors);
        }

        var wanted = new ModuleSwitches(
            body.Time.GetValueOrDefault(),
            body.Staffing.GetValueOrDefault(),
            body.Clients.GetValueOrDefault(),
            body.Billing.GetValueOrDefault());
        var changed = await StoreAsync(companyId, userId, wanted, cancellationToken);
        activity?.SetTag(TelemetryAttributes.Outcome, changed ? "saved" : "unchanged");
        return new CompanyModulesSave.Saved(wanted);
    }

    /// <summary>The field errors of a body: a missing switch, or Billing without what it needs.</summary>
    internal static Dictionary<string, IReadOnlyList<string>> Errors(CompanyModulesBody body)
    {
        var errors = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (field, value) in new[]
                 {
                     ("time", body.Time), ("staffing", body.Staffing), ("clients", body.Clients), ("billing", body.Billing),
                 })
        {
            if (value is null)
            {
                errors[field] = [Required];
            }
        }

        if (body.Billing == true && (body.Time == false || body.Clients == false))
        {
            errors["billing"] = [BillingNeeds];
        }

        return errors;
    }

    /// <summary>
    /// The row is locked for the comparison, so of two saves at once the later one reads what the earlier wrote and each
    /// audits its own change.
    /// </summary>
    private async Task<bool> StoreAsync(Guid companyId, Guid userId, ModuleSwitches wanted, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var company = (await db.Set<Company>()
                .FromSql($"SELECT * FROM company WHERE id = {companyId} FOR UPDATE")
                .ToListAsync(cancellationToken))
            .Single();
        var stored = new ModuleSwitches(
            company.TimeEnabled, company.StaffingEnabled, company.ClientsEnabled, company.BillingEnabled);
        if (stored == wanted)
        {
            return false;
        }

        var now = time.GetUtcNow();
        company.SwitchModules(wanted, now);
        var changes = new JsonObject { ["before"] = Json(stored), ["after"] = Json(wanted) };
        db.Add(AuditEventEntity.Record(
            ids.NewId(), companyId, null, userId, token.Token?.TokenId, "company.modules_changed", "company", [companyId],
            changes.ToJsonString(), now));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        LogChanged(companyId, wanted.Time, wanted.Staffing, wanted.Clients, wanted.Billing);
        return true;
    }

    private static JsonObject Json(ModuleSwitches switches) => new()
    {
        ["time"] = switches.Time,
        ["staffing"] = switches.Staffing,
        ["clients"] = switches.Clients,
        ["billing"] = switches.Billing,
    };

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Company {CompanyId} modules set: time {Time}, staffing {Staffing}, clients {Clients}, billing {Billing}")]
    private partial void LogChanged(Guid companyId, bool time, bool staffing, bool clients, bool billing);
}
