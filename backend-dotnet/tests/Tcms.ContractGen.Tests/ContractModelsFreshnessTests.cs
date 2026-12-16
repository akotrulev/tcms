using NSwag;
using Tcms.Http.Contract;

namespace Tcms.ContractGen.Tests;

[TestFixture]
public sealed class ContractModelsFreshnessTests
{
    private static readonly string Root = BackendRoot.Find(TestContext.CurrentContext.TestDirectory, File.Exists);

    [Test]
    public async Task Should_MatchTheCommittedFile_When_RegeneratedFromTheContract()
    {
        var yaml = await File.ReadAllTextAsync(Path.Combine(Root, ContractPaths.OpenApi));
        var committed = await File.ReadAllTextAsync(Path.Combine(Root, ContractPaths.Models));

        var regenerated = await ContractModelGenerator.GenerateAsync(yaml, CancellationToken.None);

        Assert.That(
            regenerated,
            Is.EqualTo(committed),
            "ContractModels.g.cs is stale: run `dotnet run --project tools/Tcms.ContractGen` from backend-dotnet/.");
    }

    [Test]
    public async Task Should_DeclareOneTypePerComponentSchema_When_TheModelsAreCompiled()
    {
        var yaml = await File.ReadAllTextAsync(Path.Combine(Root, ContractPaths.OpenApi));
        var document = await OpenApiYamlDocument.FromYamlAsync(yaml, CancellationToken.None);
        var declared = typeof(Problem).Assembly.GetExportedTypes()
            .Where(type => type.Namespace == ContractModelGenerator.Namespace)
            .Select(type => type.Name)
            .ToHashSet(StringComparer.Ordinal);

        var missing = document.Components.Schemas.Keys.Where(name => !declared.Contains(name));

        Assert.That(missing, Is.Empty);
    }
}
