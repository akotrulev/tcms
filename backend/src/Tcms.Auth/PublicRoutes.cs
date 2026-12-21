using Microsoft.AspNetCore.Http;

namespace Tcms.Auth;

/// <summary>
/// The routes an anonymous caller may reach — exactly the Java's (<c>auth/SecurityConfiguration.java:89-93</c>):
/// <c>/api/v1/auth/**</c>, because every endpoint under it exists to be reached without a session, and the container's
/// health probe, and since plan 035 the <c>PUT</c> of an upload link, whose token is the credential, and since plan 038 a GitHub delivery, whose signature is. Enumerated, never pattern-matched higher up the tree: a wildcard there is the arrangement where one
/// forgotten annotation publishes an endpoint. <c>/actuator/**</c> beyond health stays closed.
/// </summary>
internal static class PublicRoutes
{
    public const string AuthPrefix = "/api/v1/auth";

    public const string UploadLinks = "/api/v1/upload-links";

    /// <summary>
    /// GitHub's deliveries (plan 038): signed with the connection's secret, which the receiver checks, so a session is no
    /// credential here. Exactly this prefix, with the hook id under it.
    /// </summary>
    public const string GithubHooks = "/api/v1/hooks/github";

    private const string Health = "/actuator/health";

    /// <summary><see cref="IsPublic(PathString)"/>, or the one anonymous write: a <c>PUT</c> to one upload link.</summary>
    public static bool IsPublic(HttpRequest request) =>
        IsPublic(request.Path) || (HttpMethods.IsPut(request.Method) && IsUploadLink(request.Path));

    public static bool IsPublic(PathString path) =>
        path.StartsWithSegments(AuthPrefix, StringComparison.Ordinal)
        || IsGithubHook(path)
        || path.StartsWithSegments(Health, StringComparison.Ordinal);

    /// <summary>A GitHub delivery's path: the one public route whose request is never authenticated, whatever it carries.</summary>
    public static bool IsGithubHook(PathString path) => path.StartsWithSegments(GithubHooks, StringComparison.Ordinal);

    private static bool IsUploadLink(PathString path) =>
        path.StartsWithSegments(UploadLinks, StringComparison.Ordinal, out var rest)
        && rest.Value?.Trim('/') is { Length: > 0 } token
        && !token.Contains('/', StringComparison.Ordinal);
}
