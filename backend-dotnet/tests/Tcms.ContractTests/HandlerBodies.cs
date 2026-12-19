using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Tcms.Http;
using Tcms.Server;
using Tcms.Server.UnitTests;

namespace Tcms.ContractTests;

/// <summary>
/// What each mapped handler reads and writes as JSON, computed from the app's endpoint table and the handlers' compiled code.
/// A body read is the bound parameter, or the type a handler reads by hand (<c>PatchBody.As&lt;T&gt;</c>,
/// <c>JsonSerializer.Deserialize&lt;T&gt;</c>). A body written is the <c>T</c> of a generic <c>Results</c> factory. Handlers
/// declare no response metadata (they answer <c>Task&lt;IResult&gt;</c>), so the call is followed from the handler through
/// its own class and through every method that answers an <c>IResult</c>.
/// </summary>
internal sealed class HandlerBodies
{
    private const string TcmsAssemblies = "Tcms.";

    private HandlerBodies(IReadOnlyDictionary<string, Bodies> operations, IReadOnlyList<string> unreached)
    {
        Operations = operations;
        UnreachedWriters = unreached;
    }

    /// <summary>By <see cref="RouteKey"/>, prefix included.</summary>
    public IReadOnlyDictionary<string, Bodies> Operations { get; }

    /// <summary>Methods that write or read a typed body and that no handler was seen to reach: the walk's blind spots.</summary>
    public IReadOnlyList<string> UnreachedWriters { get; }

    public static async Task<HandlerBodies> ReadAsync(CancellationToken cancellationToken)
    {
        await using var app = await TcmsApp.BuildAsync([], cancellationToken);
        var operations = new Dictionary<string, Bodies>(StringComparer.Ordinal);
        var reached = new HashSet<(Module, int)>();
        foreach (var endpoint in RouteTable.Endpoints(app))
        {
            if (endpoint.Metadata.GetMetadata<MethodInfo>() is not { } handler)
            {
                continue;
            }

            var bodies = Read(handler, endpoint.Metadata.GetMetadata<IAcceptsMetadata>()?.RequestType, reached);
            foreach (var key in RouteTable.Keys(endpoint))
            {
                operations[key] = bodies;
            }
        }

        var unreached = typeof(TcmsApp).Assembly.GetReferencedAssemblies()
            .Where(name => name.Name!.StartsWith(TcmsAssemblies, StringComparison.Ordinal))
            .Select(Assembly.Load)
            .Append(typeof(TcmsApp).Assembly)
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMethods(
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(method => method.GetMethodBody() is not null && CompiledCalls.Of(method).Any(IsTypedBody))
            .Where(method => !reached.Contains(Identity(CompiledCalls.BodyOf(method))))
            .Select(method => $"{method.DeclaringType!.FullName}.{method.Name}")
            .ToList();
        return new HandlerBodies(operations, unreached);
    }

    private static Bodies Read(MethodInfo handler, Type? bound, HashSet<(Module, int)> reached)
    {
        var read = new HashSet<Type>();
        var written = new HashSet<Type>();
        if (bound is not null && bound != typeof(JsonElement))
        {
            read.Add(bound);
        }

        var owner = Outermost(handler.DeclaringType!);
        var seen = new HashSet<MethodBase> { handler };
        var pending = new Queue<MethodBase>([handler]);
        while (pending.TryDequeue(out var method))
        {
            reached.Add(Identity(CompiledCalls.BodyOf(method)));
            foreach (var callee in CompiledCalls.Of(method))
            {
                if (IsTypedBody(callee) || IsDeserialize(callee))
                {
                    (callee.DeclaringType == typeof(Results) ? written : read).Add(callee.GetGenericArguments()[0]);
                }

                var type = callee.DeclaringType!;
                if (type.Assembly.GetName().Name!.StartsWith(TcmsAssemblies, StringComparison.Ordinal)
                    && (Outermost(type) == owner || AnswersAResult(callee))
                    && seen.Add(callee))
                {
                    pending.Enqueue(callee);
                }
            }
        }

        var readsByHand = bound == typeof(JsonElement) && read.Count == 0;
        return new Bodies(read, written, readsByHand);
    }

    /// <summary>A body crossing the wire, wherever it is called from.</summary>
    private static bool IsTypedBody(MethodBase callee) =>
        callee.IsGenericMethod
        && (callee.DeclaringType == typeof(Results)
            || (callee.DeclaringType == typeof(PatchBody) && callee.Name == nameof(PatchBody.As)));

    /// <summary>A body read by hand. Counted only inside a handler's reach: a service deserializes stored JSON the same way.</summary>
    private static bool IsDeserialize(MethodBase callee) =>
        callee.IsGenericMethod && callee.DeclaringType == typeof(JsonSerializer) && callee.Name == nameof(JsonSerializer.Deserialize);

    private static bool AnswersAResult(MethodBase callee) =>
        callee is MethodInfo { ReturnType: var answer }
        && (typeof(IResult).IsAssignableFrom(answer)
            || (answer.IsGenericType && typeof(IResult).IsAssignableFrom(answer.GetGenericArguments()[0])));

    private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

    private static (Module, int) Identity(MethodBase method) => (method.Module, method.MetadataToken);

    /// <summary>One operation's JSON bodies; <c>ReadsUntyped</c> is a raw element no typed read was found for.</summary>
    internal sealed record Bodies(IReadOnlySet<Type> Read, IReadOnlySet<Type> Written, bool ReadsUntyped);
}
