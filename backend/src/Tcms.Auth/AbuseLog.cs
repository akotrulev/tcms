using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Tcms.Auth.Limits;

namespace Tcms.Auth;

/// <summary>
/// One line per refusal and per failed authentication, in one shape, under one category (<see cref="Category"/>), so
/// "who is hammering this instance" is a single filter — the Java <c>AbuseLog</c>. A refusal also counts on
/// <c>tcms.auth.rate_limited</c>.
/// </summary>
/// <remarks>
/// Departs from the Java in one field: the account as typed is <strong>not</strong> logged — plan 026 §4 keeps email out
/// of every log message — so a lock reads by route, address and limit. Every value is a stranger's input and is flattened
/// first: no control character (a newline forges a line), no whitespace or quote (they forge a field), bounded length.
/// The route is the path without its query, or a template where the path carries a secret.
/// </remarks>
internal sealed partial class AbuseLog(ILoggerFactory loggers)
{
    public const string Category = "Tcms.Auth.Abuse";

    private const int MaxValue = 254;

    private readonly ILogger logger = loggers.CreateLogger(Category);

    public void RateLimited(HttpContext http, string route, string limit, long retryAfterSeconds)
    {
        ArgumentNullException.ThrowIfNull(http);
        AuthTelemetry.RateLimited.Add(1, new KeyValuePair<string, object?>(AuthTelemetry.Bucket, limit));
        LogRateLimited(logger, http.Request.Method, Clean(route), ClientAddress.Describe(http.Connection.RemoteIpAddress), limit, retryAfterSeconds);
    }

    public void AuthFailed(HttpContext http, string route, string reason)
    {
        ArgumentNullException.ThrowIfNull(http);
        LogAuthFailed(logger, http.Request.Method, Clean(route), ClientAddress.Describe(http.Connection.RemoteIpAddress), reason);
    }

    internal static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "-";
        }

        var bounded = value.Length > MaxValue ? value[..MaxValue] : value;
        var clean = new StringBuilder(bounded.Length);
        foreach (var c in bounded)
        {
            clean.Append(char.IsControl(c) || char.IsWhiteSpace(c) || c == '"' ? '_' : c);
        }

        return clean.ToString();
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "event=rate_limited method={Method} route={Route} client_ip={ClientIp} limit={Limit} retry_after_s={RetryAfterSeconds}")]
    private static partial void LogRateLimited(ILogger logger, string method, string route, string clientIp, string limit, long retryAfterSeconds);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "event=auth_failed method={Method} route={Route} client_ip={ClientIp} reason={Reason}")]
    private static partial void LogAuthFailed(ILogger logger, string method, string route, string clientIp, string reason);
}
