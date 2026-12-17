namespace Tcms.Provisioning.UnitTests;

/// <summary>The export's partition of the catalogue and the statement per table. That both agree with the real schema is the
/// integration suite's <c>ExportTablesTests</c>.</summary>
[TestFixture]
public sealed class ExportTablesTests
{
    private static readonly IReadOnlySet<string> CompanyOwned = new HashSet<string>(StringComparer.Ordinal) { "test_case", "attachment" };

    [Test]
    public void Should_WalkInOrderAndSkipTheExcluded_When_EveryTableIsClassified()
    {
        var walked = ExportTables.Walked(["test_case", "role", "company", "schema_versions", "app_user", "attachment"], CompanyOwned);

        Assert.That(walked, Is.EqualTo(new[] { "app_user", "attachment", "company", "test_case" }));
    }

    [Test]
    public void Should_RefuseNamingThem_When_TablesAreNeitherWalkedNorExcluded()
    {
        Assert.That(() => ExportTables.Walked(["test_case", "newcomer", "another"], CompanyOwned),
            Throws.TypeOf<ExportRefusedException>().With.Message.Contains("would silently omit them: another, newcomer."));
    }

    [TestCase("test_case", "t.company_id = @company")]
    [TestCase("company", "t.id = @company")]
    [TestCase("app_user", "t.id IN (SELECT m.user_id FROM company_membership m WHERE m.company_id = @company)")]
    public void Should_FilterOnTheCompany_When_ATableIsRead(string table, string filter)
    {
        Assert.That(ExportTables.SelectRowsOf(table, ["company_id", "id"]), Is.EqualTo(
            $"SELECT (to_jsonb(t) - @dropped::text[])::text FROM \"{table}\" t WHERE {filter} ORDER BY t.\"company_id\", t.\"id\""));
    }

    [Test]
    public void Should_OrderByTheRowItself_When_TheTableHasNoPrimaryKey()
    {
        Assert.That(ExportTables.SelectRowsOf("test_case", []), Does.EndWith(" ORDER BY 1"));
    }

    [TestCase("")]
    [TestCase("Robert\"; DROP TABLE")]
    [TestCase("test-case")]
    public void Should_RefuseTheName_When_TheSchemaCouldNotHaveProducedIt(string identifier)
    {
        Assert.That(() => ExportTables.Quoted(identifier), Throws.ArgumentException);
    }
}
