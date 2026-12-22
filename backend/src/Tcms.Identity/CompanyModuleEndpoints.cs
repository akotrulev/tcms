using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Tcms.Http;
using Tcms.Http.Contract;

namespace Tcms.Identity;

/// <summary><c>PUT /company/modules</c> (plan 050). The read of the switches is <c>GET /me/permissions</c>.</summary>
public static class CompanyModuleEndpoints
{
    private const string CompanySettings = "company:settings";

    public static RouteGroupBuilder MapCompanyModuleEndpoints(this RouteGroupBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapPut("/company/modules", SaveAsync).RequirePermission(CompanySettings);
        return api;
    }

    internal static async Task<IResult> SaveAsync(
        CompanyModulesBody body, HttpContext http, CompanyModuleService modules, CancellationToken cancellationToken) =>
        Render(await modules.SaveAsync(http.User.UserId(), body, cancellationToken));

    internal static IResult Render(CompanyModulesSave outcome) => outcome switch
    {
        CompanyModulesSave.Saved { Switches: var on } =>
            Results.Ok(new CompanyModules(on.Billing, on.Clients, on.Staffing, on.Time)),
        CompanyModulesSave.Invalid invalid => ProblemResults.BadRequest(invalid.Errors),
        CompanyModulesSave.NoCompany => ProblemResults.Forbidden("Open a company before changing its modules."),
        _ => throw new InvalidOperationException($"Unmapped modules outcome {outcome.GetType().Name}."),
    };
}
