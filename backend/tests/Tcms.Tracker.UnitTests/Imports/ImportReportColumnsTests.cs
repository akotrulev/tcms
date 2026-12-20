using Tcms.Http.Contract;
using Tcms.Tracker.Imports;

namespace Tcms.Tracker.UnitTests.Imports;

/// <summary>The two JSON columns of <c>import_run</c>.</summary>
[TestFixture]
public sealed class ImportReportColumnsTests
{
    [Test]
    public void Should_ReadBackWhatWasWritten_When_TheColumnIsPeople()
    {
        ImportedPerson[] people = [new(false, "Cay", null, null)];

        var stored = ImportReportColumns.ToJson<ImportedPerson>(people);

        Assert.Multiple(() =>
        {
            Assert.That(stored, Does.Contain("\"sourceName\":\"Cay\""), "the member names the Java wrote");
            Assert.That(ImportReportColumns.Parse<ImportedPerson>(stored), Is.EqualTo(people));
        });
    }

    [Test]
    public void Should_ReadTheJavasDocument_When_TheColumnIsAMapping()
    {
        const string stored = """
            [{"sourceStatusName":"New","targetStatusId":"00000000-0000-7000-8000-000000000001",
              "targetStatusName":"New","targetStatusKind":"NOT_STARTED","issueCount":3}]
            """;

        Assert.That(ImportReportColumns.Parse<AppliedStatusMapping>(stored)[0].TargetStatusKind, Is.EqualTo(IssueStatusKind.NOT_STARTED));
    }

    [TestCase("{}")]
    [TestCase("not json")]
    public void Should_Throw_When_TheColumnCannotBeRead(string stored) =>
        Assert.That(() => ImportReportColumns.Parse<ImportedPerson>(stored), Throws.InvalidOperationException);

    [Test]
    public void Should_ReadNothing_When_TheColumnIsJsonNull() =>
        Assert.That(ImportReportColumns.Parse<ImportedPerson>("null"), Is.Empty);
}
