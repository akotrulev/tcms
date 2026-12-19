using Tcms.Repository.Persistence;

namespace Tcms.Repository.UnitTests.Suites;

/// <summary>The Java <c>Suite</c>'s factory and mutators. Every change moves <c>lock_version</c>, as <c>@Version</c> did, because the .NET entity has no provider-side bump.</summary>
[TestFixture]
public sealed class SuiteBehaviourTests
{
    private static readonly Guid Company = Guid.Parse("0193f000-0000-7000-8000-00000000a001");
    private static readonly Guid Project = Guid.Parse("0193f000-0000-7000-8000-00000000b001");
    private static readonly Guid SuiteId = Guid.Parse("0193f000-0000-7000-8000-00000000e001");
    private static readonly Guid Author = Guid.Parse("0193f000-0000-7000-8000-00000000f001");
    private static readonly Guid Editor = Guid.Parse("0193f000-0000-7000-8000-00000000f002");
    private static readonly DateTimeOffset Created = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);

    private static Suite NewSuite() =>
        Suite.Create(SuiteId, Company, Project, "TS-7", 7, "Payments", "Money in", Author, "intent-1", Created);

    [Test]
    public void Should_StartInDraftAtVersionOne_When_ASuiteIsCreated()
    {
        var suite = NewSuite();

        Assert.Multiple(() =>
        {
            Assert.That(suite.LifecycleStatus, Is.EqualTo("DRAFT"));
            Assert.That(suite.CurrentVersionNo, Is.EqualTo(1));
            Assert.That(suite.Key, Is.EqualTo("TS-7"));
            Assert.That(suite.KeySeq, Is.EqualTo(7));
            Assert.That(suite.CreatedIdempotencyKey, Is.EqualTo("intent-1"));
            Assert.That(suite.CreatedBy, Is.EqualTo(Author));
            Assert.That(suite.DeletedAt, Is.Null);
            Assert.That(suite.LockVersion, Is.Zero);
        });
    }

    [Test]
    public void Should_ChangeOnlyTheNameAndDescriptionAndStampTheEditor_When_ASuiteIsEdited()
    {
        var suite = NewSuite();

        suite.ApplyEdit("Billing", null, Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(suite.Name, Is.EqualTo("Billing"));
            Assert.That(suite.Description, Is.Null);
            Assert.That(suite.LifecycleStatus, Is.EqualTo("DRAFT"));
            Assert.That(suite.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(suite.UpdatedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(suite.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_MoveTheStatusAndTheLockVersion_When_AStatusIsApplied()
    {
        var suite = NewSuite();

        suite.ApplyStatus("APPROVED", Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(suite.LifecycleStatus, Is.EqualTo("APPROVED"));
            Assert.That(suite.CurrentVersionNo, Is.EqualTo(1), "approving mints no version: the pin names what was approved");
            Assert.That(suite.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_StampNoEditor_When_ACompositionVersionIsApplied()
    {
        var suite = NewSuite();

        suite.ApplyCompositionVersion(4);

        Assert.Multiple(() =>
        {
            Assert.That(suite.CurrentVersionNo, Is.EqualTo(4));
            Assert.That(suite.UpdatedBy, Is.EqualTo(Author));
            Assert.That(suite.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_MarkItDeletedAndStampTheActor_When_ASuiteIsSoftDeleted()
    {
        var suite = NewSuite();

        suite.SoftDelete(Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(suite.DeletedAt, Is.EqualTo(Later.UtcDateTime));
            Assert.That(suite.UpdatedBy, Is.EqualTo(Editor));
            Assert.That(suite.LockVersion, Is.EqualTo(1));
        });
    }

    [Test]
    public void Should_BeginUnpinnedWithItsAuthor_When_AVersionIsWritten()
    {
        var version = SuiteVersion.Of(SuiteId, Company, SuiteId, 2, "{\"caseIds\":[]}", "abc", Author, Later);

        Assert.Multiple(() =>
        {
            Assert.That(version.VersionNo, Is.EqualTo(2));
            Assert.That(version.Pinned, Is.False);
            Assert.That(version.CreatedBy, Is.EqualTo(Author));
        });
    }

    [Test]
    public void Should_RecordWhoFirstAddedTheCase_When_AMemberIsClaimed()
    {
        var member = SuiteCase.Of(Company, SuiteId, Author, Editor, Later);

        Assert.Multiple(() =>
        {
            Assert.That(member.AddedBy, Is.EqualTo(Editor));
            Assert.That(member.AddedAt, Is.EqualTo(Later.UtcDateTime));
        });
    }

    [Test]
    public void Should_HoldTheTagExactly_When_ARuleIsWritten() =>
        Assert.That(SuiteTagRule.Of(Company, SuiteId, "Smoke").Tag, Is.EqualTo("Smoke"));

    [Test]
    public void Should_MoveInPlace_When_AnAttachmentIsReordered()
    {
        var attachment = SuiteCondition.Of(Author, Company, SuiteId, Editor, "PRE", 0);

        attachment.MoveTo(3);

        Assert.Multiple(() =>
        {
            Assert.That(attachment.Position, Is.EqualTo(3));
            Assert.That(attachment.Id, Is.EqualTo(Author));
            Assert.That(attachment.Kind, Is.EqualTo("PRE"));
        });
    }
}
