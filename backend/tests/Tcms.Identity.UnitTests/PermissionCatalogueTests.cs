namespace Tcms.Identity.UnitTests;

/// <summary>
/// The C# catalogue against its third copy, <c>frontend/src/lib/permissions.ts</c> (plan 026 B2), and the catalogue's own
/// refusals. The table copy is compared by <c>PermissionEvaluatorTests</c>: an Instance Admin holds exactly the catalogue.
/// </summary>
[TestFixture]
public sealed class PermissionCatalogueTests
{
    [Test]
    public void Should_HoldExactlyTheSpasKeys_When_ComparedWithPermissionsTs()
    {
        var spa = PermissionsTs.Keys();

        Assert.Multiple(() =>
        {
            Assert.That(spa, Has.Count.GreaterThan(30), "the reader found the permissionAreas map");
            Assert.That(PermissionKeys.All, Is.EquivalentTo(spa));
            Assert.That(PermissionKeys.All, Is.Unique);
        });
    }

    [Test]
    public void Should_HoldNoWildcard_When_TheDefaultCatalogueIsRead()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PermissionCatalogue.Default.Keys, Is.EquivalentTo(PermissionKeys.All));
            Assert.That(PermissionCatalogue.Default.Contains("*"), Is.False, "holding everything is derived, never stored");
        });
    }

    [Test]
    public void Should_NameTheMigration_When_TheCatalogueIsEmpty()
    {
        Assert.That(() => new PermissionCatalogue([]),
            Throws.InvalidOperationException.With.Message.Contains("V1__initial_schema.sql"));
    }

    [Test]
    public void Should_CompareWithCase_When_AKeyDiffersOnlyInCase()
    {
        Assert.That(PermissionCatalogue.Default.Contains("CASE:READ"), Is.False);
    }
}
