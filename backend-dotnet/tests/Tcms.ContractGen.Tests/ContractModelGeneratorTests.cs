namespace Tcms.ContractGen.Tests;

[TestFixture]
public sealed class ContractModelGeneratorTests
{
    private const string Contract = """
        openapi: 3.1.0
        info: { title: t, version: '1' }
        paths: {}
        components:
          schemas:
            Listed:
              type: object
              required: [name]
              properties:
                name: { type: string }
            Mapped:
              type: object
              required: [name]
              properties:
                name: { type: string }
              additionalProperties: { type: string }
            Colour:
              type: string
              enum: [deep-red, BLUE]
        """;

    [Test]
    public async Task Should_GiveNoExtensionDataBag_When_TheSchemaListsItsProperties()
    {
        var code = await ContractModelGenerator.GenerateAsync(Contract, CancellationToken.None);

        Assert.That(Section(code, "record Listed"), Does.Not.Contain("JsonExtensionData"));
    }

    [Test]
    public async Task Should_KeepTheExtensionDataBag_When_TheSchemaDeclaresAnAdditionalPropertiesSchema()
    {
        var code = await ContractModelGenerator.GenerateAsync(Contract, CancellationToken.None);

        Assert.That(Section(code, "record Mapped"), Does.Contain("JsonExtensionData"));
    }

    [Test]
    public async Task Should_NameEachEnumMemberAsTheContractSpellsIt_When_SerializedBySystemTextJson()
    {
        var code = await ContractModelGenerator.GenerateAsync(Contract, CancellationToken.None);

        Assert.That(Section(code, "enum Colour"), Does.Contain("JsonStringEnumMemberName(@\"deep-red\")"));
    }

    [Test]
    public async Task Should_EmitLineFeedsAndOneTrailingNewline_When_Generated()
    {
        var code = await ContractModelGenerator.GenerateAsync(Contract, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(code, Does.Not.Contain("\r"));
            Assert.That(code, Does.EndWith("}\n"));
        });
    }

    [Test]
    public async Task Should_DeclareTheContractNamespace_When_Generated()
    {
        var code = await ContractModelGenerator.GenerateAsync(Contract, CancellationToken.None);

        Assert.That(code, Does.Contain($"namespace {ContractModelGenerator.Namespace}"));
    }

    private static string Section(string code, string declaration)
    {
        var start = code.IndexOf(declaration, StringComparison.Ordinal);
        var end = code.IndexOf("[System.CodeDom.Compiler.GeneratedCode", start, StringComparison.Ordinal);
        return end < 0 ? code[start..] : code[start..end];
    }
}
