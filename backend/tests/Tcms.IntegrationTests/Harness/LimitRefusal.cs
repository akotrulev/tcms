using System.Globalization;
using System.Net;
using RestSharp;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// What a caller is told when a limit refuses it: the status, the <c>Retry-After</c> seconds (null when absent),
/// the content type, the header names and the body — read off a response so a test asserts on values.
/// </summary>
public sealed record LimitRefusal(
    HttpStatusCode Status, int? RetryAfterSeconds, string ContentType, IReadOnlyList<string> HeaderNames, string Body)
{
    public static LimitRefusal From(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var headers = (response.Headers ?? []).Concat(response.ContentHeaders ?? []).ToList();
        var retryAfter = headers.FirstOrDefault(header => string.Equals(header.Name, "Retry-After", StringComparison.OrdinalIgnoreCase));
        return new LimitRefusal(
            response.StatusCode,
            retryAfter?.Value is string seconds ? int.Parse(seconds, CultureInfo.InvariantCulture) : null,
            response.ContentType ?? string.Empty,
            headers.Select(header => header.Name ?? string.Empty).Order(StringComparer.OrdinalIgnoreCase).ToList(),
            response.Content ?? string.Empty);
    }
}
