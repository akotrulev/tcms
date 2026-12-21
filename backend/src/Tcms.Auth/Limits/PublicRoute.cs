using Microsoft.AspNetCore.Http;

namespace Tcms.Auth.Limits;

/// <summary>
/// What a public request is, for the limits and the log (the Java <c>PublicRouteLimitFilter.Route</c>).
/// </summary>
/// <param name="Route">The path as it may be logged: an invitation or upload-link token replaced by <c>{token}</c>.</param>
/// <param name="Token">What the per-token bucket counts — the invitation token, or a callback's OAuth <c>state</c> — or null.</param>
internal sealed record PublicRoute(string Route, string? Token)
{
    public const string Invitations = PublicRoutes.AuthPrefix + "/invitations/";

    private const string UploadLink = PublicRoutes.UploadLinks + "/{token}";

    private const string GithubHook = PublicRoutes.GithubHooks + "/{hookId}";

    /// <summary>Longer than any token this API issues; a longer value is bounded, never trusted.</summary>
    private const int MaxTokenKey = 128;

    public static PublicRoute Of(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.Path.Value ?? string.Empty;
        if (CarriesAnUploadToken(request.Path))
        {
            return new PublicRoute(UploadLink, null);
        }

        if (CarriesAHookId(request.Path))
        {
            return new PublicRoute(GithubHook, null);
        }

        if (path.StartsWith(Invitations, StringComparison.Ordinal))
        {
            var rest = path[Invitations.Length..];
            var slash = rest.IndexOf('/', StringComparison.Ordinal);
            var token = slash < 0 ? rest : rest[..slash];
            var suffix = slash < 0 ? string.Empty : rest[slash..];
            return new PublicRoute(Invitations + "{token}" + suffix, Bounded(token));
        }

        return path.EndsWith("/callback", StringComparison.Ordinal)
            ? new PublicRoute(path, Bounded(request.Query["state"].ToString()))
            : new PublicRoute(path, null);
    }

    /// <summary>Anything under the upload links, in whatever case routing would still match it.</summary>
    public static bool CarriesAnUploadToken(PathString path) =>
        path.StartsWithSegments(PublicRoutes.UploadLinks, StringComparison.OrdinalIgnoreCase, out var rest) && rest.HasValue;

    /// <summary>Anything under the GitHub hooks: the hook id names a connection, so it stays out of the span and the log.</summary>
    public static bool CarriesAHookId(PathString path) =>
        path.StartsWithSegments(PublicRoutes.GithubHooks, StringComparison.OrdinalIgnoreCase, out var rest) && rest.HasValue;

    private static string? Bounded(string? value) =>
        string.IsNullOrEmpty(value) ? null : value.Length > MaxTokenKey ? value[..MaxTokenKey] : value;
}
