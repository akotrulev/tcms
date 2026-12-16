using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// <c>GET /actuator/health</c>, the path and body the Java actuator answered: <c>{"status":"UP"}</c> with 200,
/// or <c>DOWN</c> with 503 when a registered check fails. It checks only what is registered with
/// <c>AddHealthChecks()</c> — the database (<see cref="DatabaseHealthCheck"/>).
/// </summary>
public static class HealthEndpoint
{
    public const string Path = "/actuator/health";

    public static IEndpointConventionBuilder MapTcmsHealth(this IEndpointRouteBuilder app) =>
        app.MapHealthChecks(Path, new HealthCheckOptions { ResponseWriter = WriteAsync })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));

    public static Task WriteAsync(HttpContext httpContext, HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(report);
        var status = report.Status == HealthStatus.Unhealthy ? "DOWN" : "UP";
        return httpContext.Response.WriteAsJsonAsync(
            new ActuatorHealth(status), TcmsJson.Options, httpContext.RequestAborted);
    }
}

/// <summary>The actuator's body.</summary>
public sealed record ActuatorHealth(string Status);
