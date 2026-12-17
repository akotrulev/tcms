using YamlDotNet.RepresentationModel;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Schemas of <c>docs/specs/openapi.yaml</c> read as the document says them (plan 027 Q3): what a computed check compares the
/// server's behaviour to. The Java tests called <c>OpenApiContract.requiredOf</c>.
/// </summary>
public static class ContractSchemas
{
    /// <summary>The <c>required</c> array of <c>components.schemas.&lt;schema&gt;</c>, in the order written.</summary>
    public static async Task<IReadOnlyList<string>> RequiredOfAsync(string schema, CancellationToken cancellationToken)
    {
        var yaml = await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, cancellationToken);
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        var components = (YamlMappingNode)root.Children[new YamlScalarNode("components")];
        var schemas = (YamlMappingNode)components.Children[new YamlScalarNode("schemas")];
        if (!schemas.Children.TryGetValue(new YamlScalarNode(schema), out var node))
        {
            throw new InvalidOperationException($"{RepositoryFiles.Contract} has no schema {schema}.");
        }

        var required = ((YamlMappingNode)node).Children.TryGetValue(new YamlScalarNode("required"), out var list)
            ? ((YamlSequenceNode)list).Children.Select(item => ((YamlScalarNode)item).Value!).ToList()
            : [];
        return required.Count > 0 ? required : throw new InvalidOperationException($"{schema} declares no required members — fix this read.");
    }
}
