using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Identity;

/// <summary>
/// Refuses a request for a module the scope's company has switched off. With no company open it passes through: there is
/// no switch to ask, and the route answers as it would without this filter.
/// </summary>
internal sealed class ModuleEndpointFilter(CompanyModule module) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        if (http.RequestServices.GetRequiredService<ICompanyContext>().CompanyId is null
            || await http.RequestServices.GetRequiredService<ICompanyModules>().IsOnAsync(module, http.RequestAborted))
        {
            return await next(context);
        }

        IdentityTelemetry.ModuleRefusals.Add(1, new TagList { { "module", IdentityTelemetry.TagOf(module) } });
        return ProblemResults.ModuleOff(module.ToString());
    }
}
