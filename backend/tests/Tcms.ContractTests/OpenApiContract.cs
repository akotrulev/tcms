using System.Collections.Frozen;
using YamlDotNet.RepresentationModel;

namespace Tcms.ContractTests;

/// <summary>
/// <c>docs/specs/openapi.yaml</c> parsed <strong>as written</strong> — the Java <c>OpenApiContract</c>. An OpenAPI object model
/// fills in defaults, collapses <c>$ref</c> and drops what it does not recognise, and every defect these tests look for is a
/// property of the source text: an absent <c>required</c>, an absent <c>4xx</c>, a <c>nullable</c> the generator ignores.
/// </summary>
internal sealed class OpenApiContract
{
    private const string SchemaRefPrefix = "#/components/schemas/";

    private static readonly FrozenSet<string> OperationKeys =
        new[] { "get", "put", "post", "delete", "options", "head", "patch", "trace" }.ToFrozenSet(StringComparer.Ordinal);

    private readonly YamlMappingNode _root;

    private OpenApiContract(YamlMappingNode root) => _root = root;

    /// <summary>The contract as linked into this project's output.</summary>
    public static OpenApiContract Load()
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "openapi.yaml"))));
        return new OpenApiContract((YamlMappingNode)stream.Documents[0].RootNode);
    }

    /// <summary>Every operation in the document, in declaration order.</summary>
    public IReadOnlyList<Operation> Operations() =>
        Entries(Map(_root, "paths"))
            .SelectMany(path => Entries(AsMap(path.Value))
                .Where(entry => OperationKeys.Contains(entry.Key))
                .Select(entry => new Operation(path.Key, entry.Key, AsMap(entry.Value))))
            .ToList();

    /// <summary>The query parameters declared on a path item itself, per path; paths with none are absent.</summary>
    public IReadOnlyList<(string Path, IReadOnlyList<string> Names, IReadOnlyList<string> Methods)> PathLevelQueryParameters() =>
        Entries(Map(_root, "paths"))
            .Select(path => (
                Path: path.Key,
                Names: (IReadOnlyList<string>)Items(Child(AsMap(path.Value), "parameters"))
                    .Select(parameter => Resolve(AsMap(parameter)))
                    .Where(parameter => Text(parameter, "in") == "query")
                    .Select(parameter => Text(parameter, "name")!)
                    .ToList(),
                Methods: (IReadOnlyList<string>)Entries(AsMap(path.Value))
                    .Select(entry => entry.Key)
                    .Where(OperationKeys.Contains)
                    .Select(method => method.ToUpperInvariant())
                    .ToList()))
            .Where(path => path.Names.Count > 0)
            .ToList();

    /// <summary>The query parameters an operation accepts: its path item's and its own, through <c>$ref</c>.</summary>
    public IReadOnlyList<string> QueryParametersOf(Operation operation) =>
        Items(Child(Map(Map(_root, "paths"), operation.Path), "parameters"))
            .Concat(Items(Child(operation.Body, "parameters")))
            .Select(parameter => Resolve(AsMap(parameter)))
            .Where(parameter => Text(parameter, "in") == "query")
            .Select(parameter => Text(parameter, "name")!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>The parts of an operation's <c>multipart/form-data</c> body, in declaration order; none when it has no form.</summary>
    public IReadOnlyList<FormPart> FormPartsOf(Operation operation)
    {
        var content = Map(Resolve(Map(operation.Body, "requestBody")), "content");
        if (Child(Map(content, "multipart/form-data"), "schema") is not YamlMappingNode form)
        {
            return [];
        }

        var schema = Resolve(form);
        var required = Items(Child(schema, "required")).Select(name => ((YamlScalarNode)name).Value).ToHashSet(StringComparer.Ordinal);
        return PropertiesOf(schema)
            .Select(part => new FormPart(part.Key, required.Contains(part.Key), Resolve(part.Value)))
            .ToList();
    }

    /// <summary>Every declared response of an operation, resolved, by its status code.</summary>
    public IReadOnlyList<(string Status, YamlMappingNode Response)> ResponsesOf(Operation operation) =>
        Entries(Map(operation.Body, "responses")).Select(entry => (entry.Key, Resolve(AsMap(entry.Value)))).ToList();

    /// <summary>An entry under <c>components.responses</c>; a renamed one throws rather than being checked as empty.</summary>
    public YamlMappingNode ComponentResponse(string name) =>
        Resolve(new YamlMappingNode { { "$ref", "#/components/responses/" + name } });

    /// <summary>The media types a resolved response declares a body under; empty when it declares none.</summary>
    public static IReadOnlyList<string> MediaTypesOf(YamlMappingNode response) =>
        Entries(Map(response, "content")).Select(media => media.Key).ToList();

    /// <summary>The <c>components.schemas</c> that are closed sets, with their members.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> EnumSchemas() =>
        Schemas()
            .Where(schema => Child(schema.Schema, "enum") is YamlSequenceNode)
            .ToDictionary(
                schema => schema.Name,
                schema => (IReadOnlyList<string>)Items(Child(schema.Schema, "enum")).Select(member => ((YamlScalarNode)member).Value!).ToList(),
                StringComparer.Ordinal);

    /// <summary>Follows a local <c>$ref</c> to what it names; any other node is returned unchanged.</summary>
    public YamlMappingNode Resolve(YamlMappingNode node)
    {
        if (Text(node, "$ref") is not { } reference)
        {
            return node;
        }

        var target = reference.StartsWith("#/", StringComparison.Ordinal)
            ? reference[2..].Split('/').Aggregate(
                (YamlNode?)_root,
                (current, segment) => current is YamlMappingNode map ? Child(map, segment) : null)
            : null;
        return target is YamlMappingNode found
            ? Resolve(found)
            : throw new InvalidOperationException($"Dangling or non-local $ref: {reference}");
    }

    /// <summary>The names under <c>components.schemas</c>, with each schema's node.</summary>
    public IReadOnlyList<(string Name, YamlMappingNode Schema)> Schemas() =>
        Entries(Map(Map(_root, "components"), "schemas"))
            .Select(entry => (entry.Key, AsMap(entry.Value)))
            .ToList();

    /// <summary>The component schemas that declare an object shape: <c>properties</c> of their own, or an <c>allOf</c>.</summary>
    public IReadOnlyList<(string Name, YamlMappingNode Schema)> ObjectSchemas() =>
        Schemas()
            .Where(schema => Entries(Map(schema.Schema, "properties")).Any() || Items(Child(schema.Schema, "allOf")).Any())
            .ToList();

    /// <summary>
    /// Every property a schema declares with its own schema, collected through <c>allOf</c> — <c>required</c> and
    /// <c>properties</c> do not descend, so a composition states them in places no reader holds in mind at once.
    /// </summary>
    public IReadOnlyDictionary<string, YamlMappingNode> PropertiesOf(YamlMappingNode schema)
    {
        var properties = new Dictionary<string, YamlMappingNode>(StringComparer.Ordinal);
        Collect(Resolve(schema));
        return properties;

        void Collect(YamlMappingNode node)
        {
            foreach (var property in Entries(Map(node, "properties")))
            {
                properties[property.Key] = AsMap(property.Value);
            }

            foreach (var branch in Items(Child(node, "allOf")))
            {
                Collect(Resolve(AsMap(branch)));
            }
        }
    }

    /// <summary>The <c>items</c> or <c>additionalProperties</c> schema of a node, through <c>$ref</c> and <c>allOf</c>.</summary>
    public YamlMappingNode? ElementOf(YamlMappingNode schema, string keyword)
    {
        var node = Resolve(schema);
        return Child(node, keyword) as YamlMappingNode
            ?? Items(Child(node, "allOf")).Select(branch => ElementOf(AsMap(branch), keyword)).FirstOrDefault(found => found is not null);
    }

    /// <summary>
    /// The JSON schemas an operation accepts, by location: the <c>application/json</c> body, and each object-shaped part of a
    /// form (a part the server reads as JSON).
    /// </summary>
    public IReadOnlyList<(string Location, YamlMappingNode Schema)> RequestBodies(Operation operation)
    {
        var content = Map(Resolve(Map(operation.Body, "requestBody")), "content");
        var json = Child(Map(content, "application/json"), "schema") is YamlMappingNode body
            ? [($"{operation} (request)", body)]
            : Array.Empty<(string, YamlMappingNode)>();
        var parts = Child(Map(content, "multipart/form-data"), "schema") is YamlMappingNode form
            ? PropertiesOf(form)
                .Where(part => PropertiesOf(part.Value).Count > 0)
                .Select(part => ($"{operation} (request).{part.Key}", part.Value))
                .ToArray()
            : [];
        return [.. json, .. parts];
    }

    /// <summary>The JSON schemas an operation answers with, by location, every status and both JSON media types.</summary>
    public IReadOnlyList<(string Location, YamlMappingNode Schema)> ResponseBodies(Operation operation) =>
        Entries(Map(operation.Body, "responses"))
            .SelectMany(response => Entries(Map(Resolve(AsMap(response.Value)), "content"))
                .Where(media => media.Key.EndsWith("json", StringComparison.Ordinal))
                .Select(media => (
                    Location: $"{operation} ({response.Key})",
                    Schema: Child(AsMap(media.Value), "schema") as YamlMappingNode)))
            .Where(body => body.Schema is not null)
            .Select(body => (body.Location, body.Schema!))
            .ToList();

    /// <summary>
    /// Every anonymous object shape, by the location a human finds it at: an inline property or <c>items</c> of a component
    /// schema, and an inline request or response body. An inline <c>allOf</c> branch is part of its parent, a <c>$ref</c>
    /// is the named lane, and a shape with no <c>properties</c> of its own is a free-form map or a wrapper.
    /// </summary>
    public IReadOnlyList<(string Location, YamlMappingNode Schema)> InlineObjectSchemas()
    {
        var found = new List<(string, YamlMappingNode)>();
        foreach (var (name, schema) in Schemas())
        {
            From(schema, name, anonymous: false);
        }

        foreach (var operation in Operations())
        {
            var requests = Entries(Map(Map(operation.Body, "requestBody"), "content"))
                .Select(media => (Location: $"{operation} (request)", media.Value));
            var responses = Entries(Map(operation.Body, "responses"))
                .SelectMany(response => Entries(Map(Resolve(AsMap(response.Value)), "content"))
                    .Select(media => (Location: $"{operation} ({response.Key})", media.Value)));
            foreach (var (location, media) in requests.Concat(responses))
            {
                if (Child(AsMap(media), "schema") is YamlMappingNode body && Text(body, "$ref") is null)
                {
                    From(body, location, anonymous: true);
                }
            }
        }

        return found;

        void From(YamlMappingNode schema, string location, bool anonymous)
        {
            var parts = InlineParts(schema).ToList();
            if (anonymous && parts.Any(part => Entries(Map(part, "properties")).Any()))
            {
                found.Add((location, schema));
            }

            foreach (var property in parts.SelectMany(part => Entries(Map(part, "properties"))))
            {
                var child = AsMap(property.Value);
                if (Text(child, "$ref") is not null)
                {
                    continue;
                }

                if (Child(child, "items") is YamlMappingNode items)
                {
                    if (Text(items, "$ref") is null)
                    {
                        From(items, $"{location}.{property.Key}[]", anonymous: true);
                    }

                    continue;
                }

                From(child, $"{location}.{property.Key}", anonymous: true);
            }
        }

        static IEnumerable<YamlMappingNode> InlineParts(YamlMappingNode schema) =>
            Items(Child(schema, "allOf"))
                .Select(AsMap)
                .Where(branch => Text(branch, "$ref") is null)
                .SelectMany(InlineParts)
                .Prepend(schema);
    }

    /// <summary>Every mapping node in the document, with a JSON-pointer-ish location naming the line to edit.</summary>
    public IEnumerable<(string Location, YamlMappingNode Node)> Walk()
    {
        return From(_root, "");

        static IEnumerable<(string, YamlMappingNode)> From(YamlNode node, string location) => node switch
        {
            YamlMappingNode map => Entries(map)
                .SelectMany(entry => From(entry.Value, $"{location}.{entry.Key}"))
                .Prepend((location.Length == 0 ? "(root)" : location, map)),
            YamlSequenceNode list => list.Children.SelectMany((child, index) => From(child, $"{location}[{index}]")),
            _ => [],
        };
    }

    /// <summary>The component schema a node references, if it is a <c>$ref</c> to one.</summary>
    public static string? SchemaNameOf(YamlMappingNode node) =>
        Text(node, "$ref") is { } reference && reference.StartsWith(SchemaRefPrefix, StringComparison.Ordinal)
            ? reference[SchemaRefPrefix.Length..]
            : null;

    public static YamlNode? Child(YamlMappingNode owner, string key) =>
        owner.Children.TryGetValue(new YamlScalarNode(key), out var child) ? child : null;

    public static string? Text(YamlMappingNode owner, string key) => (Child(owner, key) as YamlScalarNode)?.Value;

    public static IEnumerable<(string Key, YamlNode Value)> Entries(YamlMappingNode map) =>
        map.Children.Select(entry => (((YamlScalarNode)entry.Key).Value ?? "", entry.Value));

    public static YamlMappingNode Map(YamlMappingNode owner, string key) =>
        Child(owner, key) is { } child ? AsMap(child) : new YamlMappingNode();

    private static YamlMappingNode AsMap(YamlNode node) => node as YamlMappingNode ?? new YamlMappingNode();

    private static IEnumerable<YamlNode> Items(YamlNode? node) => (node as YamlSequenceNode)?.Children ?? [];

    /// <summary>One part of a form, with its schema resolved.</summary>
    internal sealed record FormPart(string Name, bool Required, YamlMappingNode Schema);

    /// <summary>One HTTP operation; <see cref="ToString"/> is how it reads in a failure message.</summary>
    internal sealed record Operation(string Path, string Method, YamlMappingNode Body)
    {
        public IReadOnlyList<string> ResponseCodes => Entries(Map(Body, "responses")).Select(response => response.Key).ToList();

        public override string ToString() => $"{Method.ToUpperInvariant()} {Path}";
    }
}
