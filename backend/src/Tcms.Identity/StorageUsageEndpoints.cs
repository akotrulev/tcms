using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary>
/// <c>/storage-usage</c> (plan 035): the company's figures under <c>company:settings</c>, the instance's under
/// <c>system:settings</c>.
/// </summary>
public static class StorageUsageEndpoints
{
    private const string CompanySettings = "company:settings";
    private const string SystemSettings = "system:settings";

    public static RouteGroupBuilder MapStorageUsageEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/storage-usage", CompanyAsync).RequirePermission(CompanySettings);
        api.MapGet("/storage-usage/instance", InstanceAsync);
        return api;
    }

    internal static async Task<IResult> CompanyAsync(StorageUsageService usage, CancellationToken cancellationToken) =>
        Results.Ok(await usage.CompanyAsync(cancellationToken));

    /// <summary>
    /// Asked instance-wide whatever company the session has open, which <c>RequirePermission</c> does not do, so the refusal
    /// names the instance.
    /// </summary>
    internal static async Task<IResult> InstanceAsync(
        HttpContext http, IPermissionEvaluator permissions, StorageUsageService usage, CancellationToken cancellationToken) =>
        (await permissions.EvaluateInstanceWideAsync(http.User.UserId(), cancellationToken)).Has(SystemSettings)
            ? Results.Ok(await usage.InstanceAsync(cancellationToken))
            : ProblemResults.Forbidden(
                $"This needs the {SystemSettings} permission on this instance, which you do not hold.",
                SystemSettings,
                ProblemScope.SYSTEM);
}
