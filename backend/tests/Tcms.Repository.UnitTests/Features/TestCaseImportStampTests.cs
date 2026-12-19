using Tcms.Repository.Persistence;
using static Tcms.Repository.UnitTests.Cases.CaseEditFixtures;

namespace Tcms.Repository.UnitTests.Features;

/// <summary>The provenance triple an import stamps beside the edit: not authored content, so not a version and not an author.</summary>
[TestFixture]
public sealed class TestCaseImportStampTests
{
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000f721");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Test]
    public void Should_RecordWhereTheCaseCameFromAndMoveTheVersion_When_AnImportStampsIt()
    {
        var row = TestCase.Create(Guid.Parse("0193f000-0000-7000-8000-00000000f722"), Guid.Parse("0193f000-0000-7000-8000-00000000f723"), Guid.Parse("0193f000-0000-7000-8000-00000000f724"), "TC-1", 1, ValidOf(Request()).Edit, Author, null, Now);

        row.RecordImport("  Scenario: S", "features/a.feature", 12, Now.AddHours(2));

        Assert.Multiple(() =>
        {
            Assert.That((row.ImportedSource, row.ImportedPath, row.ImportedLine), Is.EqualTo(("  Scenario: S", "features/a.feature", (int?)12)));
            Assert.That((row.UpdatedAt, row.LockVersion, row.UpdatedBy), Is.EqualTo((Now.AddHours(2).UtcDateTime, 1L, row.UpdatedBy)));
        });
    }
}
