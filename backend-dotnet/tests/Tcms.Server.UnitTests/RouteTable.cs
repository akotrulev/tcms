namespace Tcms.Server.UnitTests;

/// <summary>An app's endpoint table, read from its endpoint data sources; the app is built, never started.</summary>
internal static class RouteTable
{
    public static IReadOnlyList<RouteEndpoint> Endpoints(IEndpointRouteBuilder app) =>
        app.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>().ToList();

    public static IEnumerable<string> Keys(RouteEndpoint endpoint) =>
        (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
            .Select(method => RouteKey.Of(method, endpoint.RoutePattern));
}
