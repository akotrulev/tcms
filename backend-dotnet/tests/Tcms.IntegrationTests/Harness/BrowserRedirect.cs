using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using RestSharp;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Where a browser-facing leg sends the browser: the status and the <c>Location</c>, with its query and fragment read
/// out — so a test asserts on values. The SSO and social legs answer <c>302</c> whatever happens, so the location is
/// the whole answer.
/// </summary>
public sealed record BrowserRedirect(HttpStatusCode Status, string Location)
{
    /// <summary>The <c>Location</c> before any <c>#</c>: what a server, a proxy log or a <c>Referer</c> would see.</summary>
    public string BeforeFragment => Location.Split('#', 2)[0];

    /// <summary>The fragment's <c>name=value</c> pairs — the SPA's landing parameters.</summary>
    public IReadOnlyDictionary<string, string> Fragment => Pairs(Location.Contains('#', StringComparison.Ordinal) ? Location.Split('#', 2)[1] : string.Empty);

    /// <summary>The query's parameters, decoded.</summary>
    public IReadOnlyDictionary<string, string> Query =>
        Pairs(BeforeFragment.Contains('?', StringComparison.Ordinal) ? BeforeFragment.Split('?', 2)[1] : string.Empty);

    /// <summary>The query parameter <paramref name="name"/>; fails naming the location when absent.</summary>
    public string QueryValue(string name) =>
        Query.TryGetValue(name, out var value) ? value : throw new InvalidOperationException($"No '{name}' in {Location}");

    /// <summary>A URL a service built for the browser to follow (no URL reads as an empty location).</summary>
    public static BrowserRedirect To(string? url) => new(HttpStatusCode.Found, url ?? string.Empty);

    /// <summary>The redirect <paramref name="response"/> answered; asserts it is a <c>302</c>, naming <paramref name="leg"/>.</summary>
    public static BrowserRedirect Expect(RestResponse response, string leg)
    {
        ArgumentNullException.ThrowIfNull(response);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Found), $"{leg} answers 302 whatever happens: {response.Content}");
        return From(response);
    }

    public static BrowserRedirect From(RestResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var location = (response.Headers ?? [])
            .FirstOrDefault(header => string.Equals(header.Name, "Location", StringComparison.OrdinalIgnoreCase))?.Value as string;
        return new BrowserRedirect(response.StatusCode, location ?? string.Empty);
    }

    private static Dictionary<string, string> Pairs(string text) =>
        QueryHelpers.ParseQuery(text).ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
}
