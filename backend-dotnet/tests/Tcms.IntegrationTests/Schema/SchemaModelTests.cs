using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Schema;

/// <summary>
/// Every table and column <c>TcmsDbContext</c> maps exists in the migrated schema with the type and nullability
/// the mapping declares — the check Hibernate's <c>ddl-auto: validate</c> made at every Java boot, which the
/// .NET host does not (plan 025 D6). Read from the host's runtime model, so every registered module is in it.
/// </summary>
[TestFixture]
[Category("DotnetOnly")]
public sealed class SchemaModelTests : DotnetOnlyTest
{
    private IReadOnlyList<TableColumn> mapped = [];
    private IReadOnlyDictionary<(string Table, string Column), TableColumn> declared =
        new Dictionary<(string Table, string Column), TableColumn>();

    [OneTimeSetUp]
    public async Task ReadTheModelAndTheCatalogue()
    {
        mapped = await MappedModel.ColumnsAsync(App);
        declared = (await new CatalogProbe(Connections).TableColumnsAsync(Cancellation))
            .ToDictionary(column => (column.Table, column.Column));
    }

    [Test]
    public void Should_FindEveryMappedColumn_When_TheSchemaIsMigrated()
    {
        var missing = mapped
            .Where(column => !declared.ContainsKey((column.Table, column.Column)))
            .Select(column => $"{column.Table}.{column.Column}")
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(mapped, Is.Not.Empty, "fixture precondition: the model maps columns");
            Assert.That(missing, Is.Empty, "mapped columns the migrated schema does not have");
        });
    }

    [Test]
    public void Should_DeclareTheDatabasesStoreType_When_AColumnIsMapped()
    {
        var mismatched = mapped
            .Where(column => declared.TryGetValue((column.Table, column.Column), out var actual) && actual.StoreType != column.StoreType)
            .Select(column => $"{column.Table}.{column.Column}: mapped {column.StoreType}, declared {declared[(column.Table, column.Column)].StoreType}")
            .ToList();

        Assert.That(mismatched, Is.Empty, "mapped column types that differ from the schema's");
    }

    [Test]
    public void Should_DeclareTheDatabasesNullability_When_AColumnIsMapped()
    {
        var mismatched = mapped
            .Where(column => declared.TryGetValue((column.Table, column.Column), out var actual) && actual.Nullable != column.Nullable)
            .Select(column => $"{column.Table}.{column.Column}: mapped nullable={column.Nullable}, declared nullable={declared[(column.Table, column.Column)].Nullable}")
            .ToList();

        Assert.That(mismatched, Is.Empty, "a NOT NULL column mapped nullable reads fine and fails on write, and the reverse throws on read");
    }

    [Test]
    public void Should_MapEveryColumnOfAMappedTable_When_TheTableIsMapped()
    {
        var mappedTables = mapped.Select(column => column.Table).ToHashSet(StringComparer.Ordinal);
        var mappedColumns = mapped.Select(column => (column.Table, column.Column)).ToHashSet();

        var unmapped = declared.Keys
            .Where(key => mappedTables.Contains(key.Table) && !mappedColumns.Contains(key))
            .Select(key => $"{key.Table}.{key.Column}")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.That(unmapped, Is.Empty, "columns of a mapped table the model does not map: scaffolding writes every column (D16)");
    }
}
