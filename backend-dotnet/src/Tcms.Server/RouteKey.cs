using Microsoft.AspNetCore.Routing.Patterns;

namespace Tcms.Server;

/// <summary>
/// A route reduced to what decides whether two routes collide: the method and the path with every
/// parameter written <c>{}</c>, so <c>{id}</c> and <c>{caseId}</c> in one position are one route, and a
/// constraint (<c>{id:guid}</c>) changes nothing.
/// </summary>
public static class RouteKey
{
    public static string Of(string method, string path) => Of(method, RoutePatternFactory.Parse(path));

    public static string Of(string method, RoutePattern pattern)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(pattern);
        return method.ToUpperInvariant() + " /" + string.Join('/', pattern.PathSegments.Select(Segment));
    }

    private static string Segment(RoutePatternPathSegment segment) =>
        string.Concat(segment.Parts.Select(part => part switch
        {
            RoutePatternLiteralPart literal => literal.Content,
            RoutePatternSeparatorPart separator => separator.Content,
            _ => "{}",
        }));
}
