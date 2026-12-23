using System.Globalization;
using System.Text.RegularExpressions;

namespace Tcms.Storage.UnitTests;

[TestFixture]
public sealed partial class AttachmentOwnerTests
{
    [TestCase(AttachmentOwner.Case, "CASE")]
    [TestCase(AttachmentOwner.Execution, "EXECUTION")]
    [TestCase(AttachmentOwner.StepResult, "STEP_RESULT")]
    [TestCase(AttachmentOwner.DocPage, "DOC_PAGE")]
    [TestCase(AttachmentOwner.Artifact, "ARTIFACT")]
    [TestCase(AttachmentOwner.Issue, "ISSUE")]
    [TestCase(AttachmentOwner.IssueComment, "ISSUE_COMMENT")]
    [TestCase(AttachmentOwner.Draft, "DRAFT")]
    [TestCase(AttachmentOwner.ReleaseCheck, "RELEASE_CHECK")]
    [TestCase(AttachmentOwner.RunResult, "RUN_RESULT")]
    [TestCase(AttachmentOwner.Finding, "FINDING")]
    public void Should_SpellTheColumnValue_When_AnOwnerIsStored(AttachmentOwner owner, string column)
    {
        Assert.That(owner.ColumnValue(), Is.EqualTo(column));
    }

    [Test]
    public void Should_Refuse_When_TheOwnerIsNotAMember()
    {
        Assert.That(() => ((AttachmentOwner)99).ColumnValue(), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    /// <summary>
    /// A computed check, not a careful reading: a member without the migration, or a migration value without a
    /// member, fails here. The last migration to spell the constraint is the one the database ends up with.
    /// </summary>
    [Test]
    public async Task Should_EqualTheSchemasCheck_When_EveryOwnerIsListed()
    {
        var scripts = Directory.GetFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "db", "migrations"), "V*.sql")
            .OrderBy(script => int.Parse(MigrationVersion().Match(Path.GetFileName(script)).Groups["version"].Value, CultureInfo.InvariantCulture));
        var schema = string.Concat(await Task.WhenAll(scripts.Select(script => File.ReadAllTextAsync(script))));

        var check = OwnerTypeCheck().Matches(schema).Last();

        Assert.That(
            Enum.GetValues<AttachmentOwner>().Select(owner => owner.ColumnValue()),
            Is.EquivalentTo(check.Groups["values"].Value.Split(',').Select(value => value.Trim().Trim('\''))));
    }

    [GeneratedRegex(@"CHECK \(owner_type IN \((?<values>[^)]*)\)\)")]
    private static partial Regex OwnerTypeCheck();

    [GeneratedRegex(@"^V(?<version>\d+)__")]
    private static partial Regex MigrationVersion();
}
