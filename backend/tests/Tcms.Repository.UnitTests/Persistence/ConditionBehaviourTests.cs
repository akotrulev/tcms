using Tcms.Http.Contract;
using Tcms.Repository.Conditions;
using Tcms.Repository.Persistence;
using Condition = Tcms.Repository.Persistence.Condition;

namespace Tcms.Repository.UnitTests.Persistence;

/// <summary>A library entry's factories and its one mutator: a fresh entry starts at version 0, and an edit moves the version and stamps the editor.</summary>
[TestFixture]
public sealed class ConditionBehaviourTests
{
    private static readonly Guid Id = Guid.Parse("0193f000-0000-7000-8000-00000000d301");
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000d302");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000d303");
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000d304");
    private static readonly Guid Editor = Guid.Parse("0193f000-0000-7000-8000-00000000d305");
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    private static Condition Created() =>
        Condition.Create(Id, Company, Project, new ConditionEdit("Log in", ConditionType.PRE, ["Open the app", "Enter \"credentials\""]), Author, Now);

    [Test]
    public void Should_StartLiveAtVersionZeroWithTheBodyAsAJsonList()
    {
        var row = Created();

        Assert.Multiple(() =>
        {
            Assert.That((row.Id, row.CompanyId, row.ProjectId), Is.EqualTo((Id, Company, Project)));
            Assert.That((row.Title, row.Type), Is.EqualTo(("Log in", "PRE")));
            Assert.That(row.Body, Is.EqualTo("""["Open the app","Enter \u0022credentials\u0022"]"""));
            Assert.That(row.LockVersion, Is.Zero);
            Assert.That(row.DeletedAt, Is.Null);
            Assert.That(row.ImportedKey, Is.Null);
            Assert.That((row.CreatedBy, row.UpdatedBy), Is.EqualTo((Author, Author)));
            Assert.That((row.CreatedAt, row.UpdatedAt), Is.EqualTo((Now.UtcDateTime, Now.UtcDateTime)));
        });
    }

    [Test]
    public void Should_BeAnOrdinaryEntryWithAProvenanceKey_When_TheImportCreatesIt()
    {
        var row = Condition.CreateImported(Id, Company, Project, new ConditionEdit("Background", ConditionType.PRE, ["Given a user"]), "bg:0123456789abcdef", null, Now);

        Assert.Multiple(() =>
        {
            Assert.That(row.ImportedKey, Is.EqualTo("bg:0123456789abcdef"));
            Assert.That((row.Title, row.Type, row.LockVersion), Is.EqualTo(("Background", "PRE", 0L)));
            Assert.That((row.CreatedBy, row.UpdatedBy), Is.EqualTo(((Guid?)null, (Guid?)null)));
        });
    }

    [Test]
    public void Should_MoveTheVersionAndStampTheEditor_When_AnEditIsApplied()
    {
        var row = Created();

        row.ApplyEdit(new ConditionEdit("Log in as an auditor", ConditionType.BOTH, ["Use the audit role"]), Editor, Now.AddHours(1));

        Assert.Multiple(() =>
        {
            Assert.That((row.Title, row.Type, row.Body), Is.EqualTo(("Log in as an auditor", "BOTH", """["Use the audit role"]""")));
            Assert.That(row.LockVersion, Is.EqualTo(1), "without a version that moves, no If-Match can ever fail");
            Assert.That((row.UpdatedBy, row.UpdatedAt), Is.EqualTo((Editor, Now.AddHours(1).UtcDateTime)));
            Assert.That((row.CreatedBy, row.CreatedAt), Is.EqualTo((Author, Now.UtcDateTime)), "the author and the creation time stay");
        });
    }
}
