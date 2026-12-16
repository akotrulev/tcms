using System.Collections.Frozen;
using YamlDotNet.RepresentationModel;

namespace Tcms.Server;

/// <summary>
/// The operations of the REST contract: every method under every <c>paths</c> entry. Read with YamlDotNet, the parser NSwag reads the same file with for the contract
/// models; Microsoft.OpenApi's reader refuses the contract's flow scalars (plan 025 D23).
/// </summary>
public static class ContractDocument
{
    private const string ResourceName = "Tcms.Server.openapi.yaml";

    private static readonly FrozenSet<string> Methods =
        new[] { "get", "put", "post", "delete", "options", "head", "patch", "trace" }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>The contract embedded in this assembly at build time.</summary>
    public static async Task<IReadOnlyList<ContractOperation>> LoadEmbeddedAsync(CancellationToken cancellationToken)
    {
        await using var yaml = typeof(ContractDocument).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The contract is not embedded as {ResourceName}.");
        using var reader = new StreamReader(yaml);
        return ReadOperations(await reader.ReadToEndAsync(cancellationToken));
    }

    public static IReadOnlyList<ContractOperation> ReadOperations(string yaml)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        var paths = (YamlMappingNode)root.Children[new YamlScalarNode("paths")];

        return paths.Children
            .SelectMany(path => ((YamlMappingNode)path.Value).Children
                .Where(entry => Methods.Contains(Scalar(entry.Key)))
                .Select(entry => new ContractOperation(Scalar(entry.Key).ToUpperInvariant(), Scalar(path.Key))))
            .ToList();
    }

    private static string Scalar(YamlNode node) => ((YamlScalarNode)node).Value ?? "";
}
