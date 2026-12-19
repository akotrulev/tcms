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

    /// <summary>
    /// The names of every query parameter declared on <paramref name="path"/>, by its path item or by any operation under it, following local
    /// <c>$ref</c>s one hop — the shared <c>Page</c> and <c>Size</c> are references, so reading inline parameters only would call the three most-used
    /// ones undeclared (Java's <c>OpenApiContract.queryParameterNames</c>).
    /// </summary>
    public static async Task<IReadOnlySet<string>> QueryParametersOfAsync(string path, CancellationToken cancellationToken)
    {
        var yaml = await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, cancellationToken);
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        var paths = (YamlMappingNode)root.Children[new YamlScalarNode("paths")];
        if (!paths.Children.TryGetValue(new YamlScalarNode(path), out var item))
        {
            throw new InvalidOperationException($"{RepositoryFiles.Contract} has no path {path}.");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        var pathItem = (YamlMappingNode)item;
        CollectQueryParameters(root, pathItem, names);
        foreach (var method in new[] { "get", "put", "post", "delete", "options", "head", "patch", "trace" })
        {
            if (pathItem.Children.TryGetValue(new YamlScalarNode(method), out var operation))
            {
                CollectQueryParameters(root, (YamlMappingNode)operation, names);
            }
        }

        return names;
    }

    /// <summary>Every path of the contract with an operation tagged <paramref name="tag"/> (plan 032 Q1).</summary>
    public static async Task<IReadOnlyList<string>> PathsTaggedAsync(string tag, CancellationToken cancellationToken)
    {
        var yaml = await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, cancellationToken);
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        var paths = (YamlMappingNode)root.Children[new YamlScalarNode("paths")];
        return paths.Children
            .Where(path => ((YamlMappingNode)path.Value).Children.Values.OfType<YamlMappingNode>().Any(operation =>
                operation.Children.TryGetValue(new YamlScalarNode("tags"), out var tags)
                && ((YamlSequenceNode)tags).Children.Cast<YamlScalarNode>().Any(named => named.Value == tag)))
            .Select(path => ((YamlScalarNode)path.Key).Value!)
            .ToList();
    }

    /// <summary>
    /// Every operation of the contract tagged <paramref name="tag"/>, as its upper-cased method and its path (plan 032 Q2): the
    /// population of a computed check, so an operation added to the contract joins it with no edit here.
    /// </summary>
    public static async Task<IReadOnlyList<(string Method, string Path)>> OperationsTaggedAsync(
        string tag, CancellationToken cancellationToken)
    {
        var yaml = await RepositoryFiles.ReadAllTextAsync(RepositoryFiles.Contract, cancellationToken);
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var root = (YamlMappingNode)stream.Documents[0].RootNode;
        var paths = (YamlMappingNode)root.Children[new YamlScalarNode("paths")];
        return (
            from path in paths.Children
            from operation in ((YamlMappingNode)path.Value).Children
            where operation.Value is YamlMappingNode body
                && body.Children.TryGetValue(new YamlScalarNode("tags"), out var tags)
                && ((YamlSequenceNode)tags).Children.Cast<YamlScalarNode>().Any(named => named.Value == tag)
            select (((YamlScalarNode)operation.Key).Value!.ToUpperInvariant(), ((YamlScalarNode)path.Key).Value!)).ToList();
    }

    private static void CollectQueryParameters(YamlMappingNode root, YamlMappingNode owner, HashSet<string> into)
    {
        if (!owner.Children.TryGetValue(new YamlScalarNode("parameters"), out var parameters))
        {
            return;
        }

        foreach (var entry in ((YamlSequenceNode)parameters).Children.Cast<YamlMappingNode>())
        {
            var parameter = entry.Children.TryGetValue(new YamlScalarNode("$ref"), out var reference) ? Resolve(root, ((YamlScalarNode)reference).Value!) : entry;
            var location = ((YamlScalarNode)parameter.Children[new YamlScalarNode("in")]).Value;
            if (location == "query")
            {
                into.Add(((YamlScalarNode)parameter.Children[new YamlScalarNode("name")]).Value!);
            }
        }
    }

    private static YamlMappingNode Resolve(YamlMappingNode root, string reference)
    {
        if (!reference.StartsWith("#/", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Only local $refs are read, got {reference}.");
        }

        var current = root;
        foreach (var segment in reference[2..].Split('/'))
        {
            current = (YamlMappingNode)current.Children[new YamlScalarNode(segment)];
        }

        return current;
    }
}
