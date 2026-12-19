using Microsoft.Net.Http.Headers;

namespace Tcms.Server;

/// <summary>
/// The security and no-cache headers on every response, the ones the Java's Spring Security wrote (plan 033 W1-03). An answer of this
/// API may carry a session token or a tenant's data, so no cache keeps one unless an endpoint says so itself. No
/// <c>Strict-Transport-Security</c>: this process answers plain HTTP, and the proxy that terminates TLS adds it.
/// </summary>
public static class TcmsResponseHeaders
{
    private const string NoCache = "no-cache, no-store, max-age=0, must-revalidate";

    public static IApplicationBuilder UseTcmsResponseHeaders(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.Use((context, next) =>
        {
            context.Response.OnStarting(static state => Apply((HttpResponse)state), context.Response);
            return next(context);
        });
    }

    private static Task Apply(HttpResponse response)
    {
        var headers = response.Headers;
        headers.TryAdd(HeaderNames.XContentTypeOptions, "nosniff");
        headers.TryAdd(HeaderNames.XXSSProtection, "0");
        headers.TryAdd(HeaderNames.XFrameOptions, "DENY");
        if (response.StatusCode != StatusCodes.Status304NotModified
            && !headers.ContainsKey(HeaderNames.CacheControl)
            && !headers.ContainsKey(HeaderNames.Pragma)
            && !headers.ContainsKey(HeaderNames.Expires))
        {
            headers.CacheControl = NoCache;
            headers.Pragma = "no-cache";
            headers.Expires = "0";
        }

        return Task.CompletedTask;
    }
}
