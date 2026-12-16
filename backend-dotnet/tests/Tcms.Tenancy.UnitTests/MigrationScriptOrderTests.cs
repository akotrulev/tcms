using Tcms.Tenancy.Persistence;

namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class MigrationScriptOrderTests
{
    [Test]
    public void Should_SortV2BeforeV10_When_TheNamesSortTheOtherWayAsText()
    {
        string[] names = ["V10__staffing.sql", "V2__pm_foundation.sql", "V1__initial_schema.sql"];

        var ordered = names.Order(MigrationScriptOrder.Instance);

        Assert.That(ordered, Is.EqualTo(new[] { "V1__initial_schema.sql", "V2__pm_foundation.sql", "V10__staffing.sql" }));
    }

    [TestCase("V1__initial_schema.sql", 1)]
    [TestCase("V15__project_color.sql", 15)]
    public void Should_ReadTheVersion_When_TheNameIsVersioned(string name, int version)
    {
        Assert.That(MigrationScriptOrder.VersionOf(name), Is.EqualTo(version));
    }

    [TestCase("R__views.sql")]
    [TestCase("V2_pm_foundation.sql")]
    [TestCase("V__nameless.sql")]
    [TestCase("v2__lower.sql")]
    [TestCase("V2__notes.txt")]
    public void Should_Refuse_When_TheNameIsNotAVersionedMigration(string name)
    {
        Assert.That(() => MigrationScriptOrder.VersionOf(name), Throws.TypeOf<FormatException>());
    }

    [Test]
    public void Should_CompareEqual_When_TheNamesAreTheSame()
    {
        Assert.That(MigrationScriptOrder.Instance.Compare("V3__tracker_core.sql", "V3__tracker_core.sql"), Is.Zero);
    }

    [Test]
    public void Should_CompareUnequal_When_TwoNamesShareAVersion()
    {
        Assert.That(MigrationScriptOrder.Instance.Compare("V3__a.sql", "V3__b.sql"), Is.Negative);
    }
}
