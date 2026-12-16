using NJsonSchema;
using NJsonSchema.CodeGeneration;
using NJsonSchema.Visitors;
using NJsonSchema.CodeGeneration.CSharp;
using NSwag;

namespace Tcms.ContractGen;

/// <summary>
/// openapi.yaml → the C# contract models, as one file (plan 025 D15). Pure: the same YAML always
/// yields the same text, so <c>ContractModelsFreshnessTests</c> can regenerate in memory and compare.
/// </summary>
public static class ContractModelGenerator
{
    public const string Namespace = "Tcms.Http.Contract";

    public static async Task<string> GenerateAsync(string yaml, CancellationToken cancellationToken)
    {
        var document = await OpenApiYamlDocument.FromYamlAsync(yaml, cancellationToken);
        var settings = new CSharpGeneratorSettings
        {
            Namespace = Namespace,
            ClassStyle = CSharpClassStyle.Record,
            GenerateNativeRecords = true,
            JsonLibrary = CSharpJsonLibrary.SystemTextJson,
            JsonLibraryVersion = 10.0m,
            GenerateNullableReferenceTypes = true,
            GenerateOptionalPropertiesAsNullable = true,
            GenerateDataAnnotations = false,
            ArrayType = "System.Collections.Generic.IReadOnlyList",
            ArrayInstanceType = "System.Collections.Generic.List",
            DictionaryType = "System.Collections.Generic.IReadOnlyDictionary",
            DictionaryInstanceType = "System.Collections.Generic.Dictionary",
        };
        new ClosePropertySchemas().Visit(document.Components.Schemas);
        var resolver = new CSharpTypeResolver(settings);
        resolver.RegisterSchemaDefinitions(document.Components.Schemas);
        var code = new ComponentsGenerator(document, settings, resolver).GenerateComponents();
        return Normalize(code);
    }

    private static string Normalize(string code) =>
        code.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd() + "\n";

    /// <summary>
    /// The contract writes <c>additionalProperties: true</c> only on a free-form map and leaves it
    /// unset on every schema that lists its properties, meaning "these and no others". JSON Schema
    /// reads unset as open, which would give every record an extension-data bag that captures and
    /// re-emits members the contract does not declare; a schema with properties is closed instead.
    /// </summary>
    private sealed class ClosePropertySchemas : JsonSchemaVisitorBase
    {
        protected override JsonSchema VisitSchema(JsonSchema schema, string path, string? typeNameHint)
        {
            if (schema.Properties.Count > 0 && schema.AdditionalPropertiesSchema is null)
            {
                schema.AllowAdditionalProperties = false;
            }

            return schema;
        }
    }

    /// <summary>
    /// <c>GeneratorBase.GenerateFile()</c> casts its root to a single <c>JsonSchema</c>; an OpenAPI
    /// document has none, so the registered component schemas are rendered as the file instead.
    /// </summary>
    private sealed class ComponentsGenerator(OpenApiDocument document, CSharpGeneratorSettings settings, CSharpTypeResolver resolver)
        : CSharpGenerator(document, settings, resolver)
    {
        public string GenerateComponents() => GenerateFile(GenerateTypes());
    }
}
