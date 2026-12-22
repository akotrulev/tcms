using Tcms.Http;

namespace Tcms.Server;

/// <summary>
/// Answers every contract operation no module has mapped yet with the 501 <c>Problem</c> (plan 025 D9),
/// so a client meets "not implemented" rather than "no such endpoint". Map it after the modules: an
/// operation a module maps is left alone, and the stub count goes down as the port goes on.
/// </summary>
/// <remarks>
/// The stubs carry the contract's paths exactly — no route constraints. A <c>{projectId:guid}</c> would
/// turn a malformed id into the container's 404 where the contract says 400.
/// </remarks>
public static class ContractStubEndpoints
{
    /// <param name="api">The <c>/api/v1</c> group.</param>
    /// <param name="operations">The contract's operations.</param>
    /// <param name="decorate">Given each stub it maps, and the operation it stands for: a module's own switch (AI off) in front of the 501.</param>
    public static RouteGroupBuilder MapContractStubs(
        this RouteGroupBuilder api,
        IReadOnlyList<ContractOperation> operations,
        Action<RouteHandlerBuilder, ContractOperation>? decorate = null)
    {
        ArgumentNullException.ThrowIfNull(api);
        ArgumentNullException.ThrowIfNull(operations);
        var mapped = MappedRouteKeys(api);
        foreach (var operation in operations.Where(op => !mapped.Contains(RouteKey.Of(op.Method, op.Path))))
        {
            var name = operation.ToString();
            var stub = api.MapMethods(operation.Path, [operation.Method], () => ProblemResults.NotImplemented(name))
                .WithMetadata(new ContractStub(operation));
            decorate?.Invoke(stub, operation);
        }

        return api;
    }

    private static HashSet<string> MappedRouteKeys(IEndpointRouteBuilder api) =>
        api.DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => RouteKey.Of(method, endpoint.RoutePattern)))
            .ToHashSet(StringComparer.Ordinal);
}
