namespace Tcms.Identity.UnitTests;

/// <summary>
/// What a held permission is, and what may not be one. Ported from
/// <c>backend/src/test/java/com/tcms/identity/PermissionSetTest.java</c>.
/// </summary>
/// <remarks>
/// The Java's <c>catalogueIsMemoized</c> is not ported: the C# catalogue is a compiled-in list (plan 026 D22), so there
/// is no read to count. Its <c>emptyCatalogueNamesTheMigration</c> is <see cref="PermissionCatalogueTests"/>'s.
/// </remarks>
[TestFixture]
public sealed class PermissionSetTests
{
    private static PermissionCatalogue CatalogueOf(params string[] keys) => new(keys);

    [Test]
    public void Should_AnswerTheQualifier_When_APermissionIsHeld()
    {
        var held = PermissionSet.Of(CatalogueOf("case:edit", "case:delete"),
            new Dictionary<string, PermissionQualifier> { ["case:edit"] = PermissionQualifier.All });

        Assert.Multiple(() =>
        {
            Assert.That(held.Has("case:edit"), Is.True);
            Assert.That(held.QualifierOf("case:edit"), Is.EqualTo(PermissionQualifier.All));
            Assert.That(held.Has("case:delete"), Is.False);
            Assert.That(held.QualifierOf("case:delete"), Is.EqualTo(PermissionQualifier.None), "absent answers None");
        });
    }

    [Test]
    public void Should_RefuseTheEntry_When_AHeldKeyIsQualifiedNone()
    {
        var catalogue = CatalogueOf("case:edit");

        var refused = Assert.Throws<ArgumentException>(() => PermissionSet.Of(catalogue,
            new Dictionary<string, PermissionQualifier> { ["case:edit"] = PermissionQualifier.None }));

        Assert.That(refused?.Message, Does.Contain("ABSENT"));
    }

    [Test]
    public void Should_RefuseTheSet_When_AKeyIsUnknownAtConstruction()
    {
        var catalogue = CatalogueOf("case:edit");

        Assert.Throws<ArgumentException>(() => PermissionSet.Of(catalogue,
            new Dictionary<string, PermissionQualifier> { ["case:edti"] = PermissionQualifier.All }));
    }

    [Test]
    public void Should_Throw_When_AnUnknownKeyIsAskedAtTheGate()
    {
        var empty = PermissionSet.Empty(CatalogueOf("case:edit"));

        Assert.Multiple(() =>
        {
            Assert.That(() => empty.Has("case:edti"), Throws.ArgumentException.With.Message.Contains("Unknown permission key"));
            Assert.That(() => empty.QualifierOf("case:edti"), Throws.ArgumentException);
        });
    }

    [Test]
    public void Should_HoldAndCoverNothing_When_TheSetIsEmpty()
    {
        var empty = PermissionSet.Empty(CatalogueOf("case:edit"));

        Assert.Multiple(() =>
        {
            Assert.That(empty.IsEmpty, Is.True);
            Assert.That(empty.Count, Is.Zero);
            Assert.That(empty.Keys, Is.Empty);
            Assert.That(empty.CoversEverything, Is.False);
        });
    }

    [Test]
    public void Should_AnswerOverSeveralKeys_When_HasAllAndHasAnyAreAsked()
    {
        var held = PermissionSet.Of(CatalogueOf("case:edit", "case:delete", "case:approve"),
            new Dictionary<string, PermissionQualifier>
            {
                ["case:edit"] = PermissionQualifier.All,
                ["case:delete"] = PermissionQualifier.Own,
            });

        Assert.Multiple(() =>
        {
            Assert.That(held.HasAll("case:edit", "case:delete"), Is.True);
            Assert.That(held.HasAll("case:edit", "case:approve"), Is.False);
            Assert.That(held.HasAny("case:approve", "case:edit"), Is.True);
            Assert.That(held.HasAny("case:approve"), Is.False);
        });
    }

    [Test]
    public void Should_ValidateEveryKey_When_HasAllMeetsAMissFirst()
    {
        var held = PermissionSet.Empty(CatalogueOf("case:edit"));

        Assert.That(() => held.HasAll("case:edit", "case:edti"), Throws.ArgumentException,
            "stopping at the first miss would let the typo through");
    }

    [Test]
    public void Should_PinTheVacuousPair_When_NoKeysAreAsked()
    {
        var held = PermissionSet.Empty(CatalogueOf("case:edit"));

        Assert.Multiple(() =>
        {
            Assert.That(held.HasAll(), Is.True);
            Assert.That(held.HasAny(), Is.False);
        });
    }

    [Test]
    public void Should_DeriveCoverageFromTheCatalogue_When_EveryKeyIsHeld()
    {
        var catalogue = CatalogueOf("case:edit", "case:delete");

        var all = PermissionSet.Of(catalogue, new Dictionary<string, PermissionQualifier>
        {
            ["case:edit"] = PermissionQualifier.All,
            ["case:delete"] = PermissionQualifier.All,
        });
        var almost = PermissionSet.Of(catalogue, new Dictionary<string, PermissionQualifier> { ["case:edit"] = PermissionQualifier.All });

        Assert.Multiple(() =>
        {
            Assert.That(all.CoversEverything, Is.True);
            Assert.That(almost.CoversEverything, Is.False);
        });
    }

    [Test]
    public void Should_KeepItsOwnCopy_When_TheCallersMapChangesAfterwards()
    {
        var source = new Dictionary<string, PermissionQualifier> { ["case:edit"] = PermissionQualifier.All };
        var held = PermissionSet.Of(CatalogueOf("case:edit", "case:delete"), source);

        source["case:delete"] = PermissionQualifier.All;

        Assert.Multiple(() =>
        {
            Assert.That(held.Has("case:delete"), Is.False);
            Assert.That(held.Qualifiers, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void Should_ListKeysInOrder_When_Rendered()
    {
        var held = PermissionSet.Of(CatalogueOf("case:edit", "case:delete"), new Dictionary<string, PermissionQualifier>
        {
            ["case:edit"] = PermissionQualifier.All,
            ["case:delete"] = PermissionQualifier.Own,
        });

        Assert.That(held.ToString(), Is.EqualTo("PermissionSet[case:delete(Own), case:edit(All)]"));
    }
}
