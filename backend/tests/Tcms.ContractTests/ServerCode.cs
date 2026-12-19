using System.Reflection;
using Tcms.Server;

namespace Tcms.ContractTests;

/// <summary>The server's compiled code: the host's assembly and every <c>Tcms.*</c> assembly it references.</summary>
internal static class ServerCode
{
    private const string Prefix = "Tcms.";

    private static readonly IReadOnlyList<Assembly> Assemblies = typeof(TcmsApp).Assembly.GetReferencedAssemblies()
        .Where(name => name.Name!.StartsWith(Prefix, StringComparison.Ordinal))
        .Select(Assembly.Load)
        .Append(typeof(TcmsApp).Assembly)
        .ToList();

    public static IEnumerable<Type> Types() => Assemblies.SelectMany(assembly => assembly.GetTypes());

    /// <summary>A type by its full name, internal ones included; a renamed one throws.</summary>
    public static Type TypeNamed(string fullName) =>
        Types().SingleOrDefault(type => type.FullName == fullName)
        ?? throw new InvalidOperationException($"No server type is named {fullName}.");

    /// <summary>Every method that has code of its own.</summary>
    public static IEnumerable<MethodBase> Methods() =>
        Types()
            .SelectMany(type => type.GetMethods(
                BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(method => method.GetMethodBody() is not null);

    public static bool Owns(Type type) => type.Assembly.GetName().Name!.StartsWith(Prefix, StringComparison.Ordinal);

    public static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

    /// <summary>One key for a method and for the state machine an <c>async</c> one runs as.</summary>
    public static (Module, int) Identity(MethodBase method)
    {
        var body = CompiledCalls.BodyOf(method);
        return (body.Module, body.MetadataToken);
    }

    public static string NameOf(MethodBase method) => $"{method.DeclaringType!.FullName}.{method.Name}";
}
