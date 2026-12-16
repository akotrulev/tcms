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
    /// member, fails here — the Java asserted the same against the live constraint.
    /// </summary>
    [Test]
    public async Task Should_EqualTheSchemasCheck_When_EveryOwnerIsListed()
    {
        var schema = await File.ReadAllTextAsync(Path.Combine(TestContext.CurrentContext.TestDirectory, "db", "migrations", "V1__initial_schema.sql"));
        var check = OwnerTypeCheck().Match(schema);

        Assert.That(
            Enum.GetValues<AttachmentOwner>().Select(owner => owner.ColumnValue()),
            Is.EquivalentTo(check.Groups["values"].Value.Split(',').Select(value => value.Trim().Trim('\''))));
    }

    [GeneratedRegex(@"owner_type\s+TEXT\s+NOT NULL\s+CHECK \(owner_type IN \((?<values>[^)]*)\)\)")]
    private static partial Regex OwnerTypeCheck();
}
