using System.Reflection;

namespace Tcms.ContractTests;

/// <summary>
/// What a handler reads off the request by hand, which no endpoint metadata records: the literal keys handed to
/// <c>Request.Query</c>, the form and its files. Followed from the handler through its own class and through every method
/// that is handed the request.
/// </summary>
internal static class RequestReads
{
    public const string NotALiteral = "(a key that is not a literal)";

    private static readonly Type[] RequestCarriers = [typeof(HttpContext), typeof(HttpRequest), typeof(IFormCollection), typeof(IQueryCollection)];

    private static readonly string[] KeyedReads = ["get_Item", "TryGetValue", "ContainsKey", "GetFile", "GetFiles"];

    /// <summary>The reads <paramref name="handler"/> can reach; every method walked is added to <paramref name="reached"/>.</summary>
    public static IReadOnlyList<Read> Of(MethodInfo handler, ISet<(Module, int)> reached)
    {
        var reads = new HashSet<Read>();
        var owner = ServerCode.Outermost(handler.DeclaringType!);
        var seen = new HashSet<MethodBase> { handler };
        var pending = new Queue<MethodBase>([handler]);
        while (pending.TryDequeue(out var method))
        {
            reached.Add(ServerCode.Identity(method));
            reads.UnionWith(In(method));
            foreach (var callee in CompiledCalls.Of(method))
            {
                var type = callee.DeclaringType!;
                if (ServerCode.Owns(type) && (ServerCode.Outermost(type) == owner || IsHandedTheRequest(callee)) && seen.Add(callee))
                {
                    pending.Enqueue(callee);
                }
            }
        }

        return [.. reads];
    }

    /// <summary>The reads <paramref name="method"/> makes itself: the key is the last literal before the call.</summary>
    public static IEnumerable<Read> In(MethodBase method)
    {
        string? literal = null;
        foreach (var operand in CompiledCalls.OperandsOf(method))
        {
            if (operand is string text)
            {
                literal = text;
                continue;
            }

            var callee = (MethodBase)operand;
            if (PlaceOf(callee) is { } place)
            {
                yield return new Read(place, literal ?? NotALiteral);
            }

            literal = null;
        }
    }

    private static Place? PlaceOf(MethodBase callee)
    {
        if (!KeyedReads.Contains(callee.Name))
        {
            return null;
        }

        if (callee.DeclaringType == typeof(IQueryCollection))
        {
            return Place.Query;
        }

        return callee.DeclaringType == typeof(IFormCollection) || callee.DeclaringType == typeof(IFormFileCollection)
            ? Place.Form
            : null;
    }

    private static bool IsHandedTheRequest(MethodBase callee) =>
        callee.GetParameters().Any(parameter => RequestCarriers.Contains(parameter.ParameterType));

    internal enum Place
    {
        Query,
        Form,
    }

    internal sealed record Read(Place From, string Key);
}
