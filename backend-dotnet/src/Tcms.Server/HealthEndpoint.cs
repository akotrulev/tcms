using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// <c>GET /actuator/health</c> and Spring's two probe groups under it, at the paths and with the bodies the Java
/// actuator answered (plan 033 D3): <c>UP</c> with 200, or <c>DOWN</c> with 503 when a check it runs fails.
/// </summary>
/// <remarks>
/// The root runs every check registered with <c>AddHealthChecks()</c> and names the groups. <c>/readiness</c> runs
/// the checks tagged <see cref="ReadinessTag"/> — the database (<see cref="DatabaseHealthCheck"/>).
/// <c>/liveness</c> runs none, so that a deployment restarting on it does not restart on a database outage.
/// </remarks>
public static class HealthEndpoint
{
    public const string Path = "/actuator/health";

    public const string LivenessPath = Path + "/liveness";

    public const string ReadinessPath = Path + "/readiness";

    public const string ReadinessTag = "readiness";

    private static readonly string[] Groups = ["liveness", ReadinessTag];

    public static void MapTcmsHealth(this IEndpointRouteBuilder app)
    {
        app.MapProbe(Path, _ => true, WriteRootAsync);
        app.MapProbe(LivenessPath, _ => false, WriteAsync);
        app.MapProbe(ReadinessPath, check => check.Tags.Contains(ReadinessTag), WriteAsync);
    }

    public static Task WriteAsync(HttpContext httpContext, HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(report);
        return httpContext.Response.WriteAsJsonAsync(
            new ActuatorHealth(Status(report)), TcmsJson.Options, httpContext.RequestAborted);
    }

    public static Task WriteRootAsync(HttpContext httpContext, HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(report);
        return httpContext.Response.WriteAsJsonAsync(
            new ActuatorRootHealth(Status(report), Groups), TcmsJson.Options, httpContext.RequestAborted);
    }

    private static void MapProbe(
        this IEndpointRouteBuilder app,
        string path,
        Func<HealthCheckRegistration, bool> predicate,
        Func<HttpContext, HealthReport, Task> writer) =>
        app.MapHealthChecks(path, new HealthCheckOptions { Predicate = predicate, ResponseWriter = writer })
            .WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));

    private static string Status(HealthReport report) => report.Status == HealthStatus.Unhealthy ? "DOWN" : "UP";
}

/// <summary>A probe group's body.</summary>
public sealed record ActuatorHealth(string Status);

/// <summary>The root's body, which also names the probe groups.</summary>
public sealed record ActuatorRootHealth(string Status, IReadOnlyList<string> Groups);
