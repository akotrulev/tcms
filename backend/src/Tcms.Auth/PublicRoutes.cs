using Microsoft.AspNetCore.Http;

namespace Tcms.Auth;

/// <summary>
/// The routes an anonymous caller may reach — exactly the Java's (<c>auth/SecurityConfiguration.java:89-93</c>):
/// <c>/api/v1/auth/**</c>, because every endpoint under it exists to be reached without a session, and the container's
/// health probe. Enumerated, never pattern-matched higher up the tree: a wildcard there is the arrangement where one
/// forgotten annotation publishes an endpoint. <c>/actuator/**</c> beyond health stays closed.
/// </summary>
internal static class PublicRoutes
{
    public const string AuthPrefix = "/api/v1/auth";

    private const string Health = "/actuator/health";

    public static bool IsPublic(PathString path) =>
        path.StartsWithSegments(AuthPrefix, StringComparison.Ordinal)
        || path.StartsWithSegments(Health, StringComparison.Ordinal);
}
