using Tcms.Storage.Persistence;

namespace Tcms.Storage.UnitTests;

/// <summary>The factories set every column, and each owner's factory writes its own <c>owner_type</c>.</summary>
[TestFixture]
public sealed class AttachmentTests
{
    private static readonly Guid Row = Guid.Parse("0193f000-0000-7000-8000-0000000000a1");
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000c001");
    private static readonly Guid Product = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly Guid Owner = Guid.Parse("0193f000-0000-7000-8000-0000000000e1");
    private static readonly Guid User = Guid.Parse("0193f000-0000-7000-8000-0000000000b1");
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.FromHours(2));

    private static readonly BlobFacts Written = new(3, "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");

    private static BlobUpload Upload() => new("shot.png", "image/png", 3, Stream.Null);

    private static readonly Func<BlobUpload, Attachment>[] Factories =
    [
        upload => Attachment.ForCase(Row, Acme, Product, Owner, "key", upload, Written, User, Now),
        upload => Attachment.ForExecution(Row, Acme, Product, Owner, "key", upload, Written, User, Now),
        upload => Attachment.ForStepResult(Row, Acme, Product, Owner, "key", upload, Written, User, Now),
        upload => Attachment.ForDocPage(Row, Acme, Product, Owner, "key", upload, Written, User, Now),
        upload => Attachment.ForArtifact(Row, Acme, Product, Owner, "key", upload, Written, User, Now),
        upload => Attachment.ForDraft(Row, Acme, Product, "key", upload, Written, User, Now),
    ];

    [TestCase(0, "CASE")]
    [TestCase(1, "EXECUTION")]
    [TestCase(2, "STEP_RESULT")]
    [TestCase(3, "DOC_PAGE")]
    [TestCase(4, "ARTIFACT")]
    [TestCase(5, "DRAFT")]
    public void Should_WriteTheOwnersType_When_ItsFactoryIsUsed(int factory, string ownerType)
    {
        Assert.That(Factories[factory](Upload()).OwnerType, Is.EqualTo(ownerType));
    }

    [Test]
    public void Should_BelongToItsUploaderInTheProject_When_AFileIsADraft()
    {
        var draft = Draft();

        Assert.Multiple(() =>
        {
            Assert.That(draft.OwnerId, Is.EqualTo(User));
            Assert.That(draft.CreatedBy, Is.EqualTo(User));
            Assert.That(draft.ProjectId, Is.EqualTo(Product));
        });
    }

    [Test]
    public void Should_MoveToTheIssue_When_ADraftIsClaimedForOne()
    {
        var draft = Draft();

        draft.ClaimForIssue(Owner);

        Assert.Multiple(() =>
        {
            Assert.That(draft.OwnerType, Is.EqualTo("ISSUE"));
            Assert.That(draft.OwnerId, Is.EqualTo(Owner));
        });
    }

    [Test]
    public void Should_MoveToTheComment_When_ADraftIsClaimedForOne()
    {
        var draft = Draft();

        draft.ClaimForComment(Owner);

        Assert.Multiple(() =>
        {
            Assert.That(draft.OwnerType, Is.EqualTo("ISSUE_COMMENT"));
            Assert.That(draft.OwnerId, Is.EqualTo(Owner));
        });
    }

    [Test]
    public void Should_RefuseASecondClaimAndKeepTheOwner_When_TheFileIsAlreadyClaimed()
    {
        var claimed = Draft();
        claimed.ClaimForIssue(Owner);

        Assert.Multiple(() =>
        {
            Assert.That(() => claimed.ClaimForComment(Row), Throws.InvalidOperationException);
            Assert.That((claimed.OwnerType, claimed.OwnerId), Is.EqualTo(("ISSUE", Owner)));
        });
    }

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    [TestCase(4)]
    public void Should_RefuseTheClaim_When_TheFileWasNeverADraft(int factory)
    {
        var attachment = Factories[factory](Upload());

        Assert.That(() => attachment.ClaimForIssue(Row), Throws.InvalidOperationException);
    }

    private static Attachment Draft() => Attachment.ForDraft(Row, Acme, Product, "key", Upload(), Written, User, Now);

    [Test]
    public void Should_SetEveryColumn_When_AnUploadIsRecorded()
    {
        var attachment = Attachment.ForExecution(Row, Acme, Product, Owner, "acme/owner/file", Upload(), Written, User, Now);

        Assert.Multiple(() =>
        {
            Assert.That(attachment.Id, Is.EqualTo(Row));
            Assert.That(attachment.CompanyId, Is.EqualTo(Acme));
            Assert.That(attachment.ProjectId, Is.EqualTo(Product));
            Assert.That(attachment.OwnerId, Is.EqualTo(Owner));
            Assert.That(attachment.StorageKey, Is.EqualTo("acme/owner/file"));
            Assert.That(attachment.Filename, Is.EqualTo("shot.png"));
            Assert.That(attachment.ContentType, Is.EqualTo("image/png"));
            Assert.That(attachment.SizeBytes, Is.EqualTo(3));
            Assert.That(attachment.Checksum, Is.EqualTo("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"));
            Assert.That(attachment.CreatedAt, Is.EqualTo(new DateTime(2026, 12, 16, 7, 0, 0, DateTimeKind.Utc)));
            Assert.That(attachment.CreatedAt.Kind, Is.EqualTo(DateTimeKind.Utc), "Npgsql refuses a non-UTC timestamptz");
            Assert.That(attachment.CreatedBy, Is.EqualTo(User));
        });
    }

    [Test]
    public void Should_KeepTheFileButTakeTheNewCaseKeyAndClone_When_ACaseIsCloned()
    {
        var source = Attachment.ForExecution(Row, Acme, Product, Owner, "old-key", Upload(), Written, userId: null, Now);
        var clone = Guid.Parse("0193f000-0000-7000-8000-0000000000a2");
        var newCase = Guid.Parse("0193f000-0000-7000-8000-0000000000e2");
        var later = Now.AddDays(1);

        var copy = Attachment.CopyForCase(clone, source, newCase, "new-key", User, later);

        Assert.Multiple(() =>
        {
            Assert.That(copy.Id, Is.EqualTo(clone));
            Assert.That(copy.CompanyId, Is.EqualTo(Acme));
            Assert.That(copy.ProjectId, Is.EqualTo(Product));
            Assert.That(copy.OwnerType, Is.EqualTo("CASE"));
            Assert.That(copy.OwnerId, Is.EqualTo(newCase));
            Assert.That(copy.StorageKey, Is.EqualTo("new-key"));
            Assert.That(copy.Filename, Is.EqualTo(source.Filename));
            Assert.That(copy.ContentType, Is.EqualTo(source.ContentType));
            Assert.That(copy.SizeBytes, Is.EqualTo(source.SizeBytes));
            Assert.That(copy.Checksum, Is.EqualTo(source.Checksum));
            Assert.That(copy.CreatedAt, Is.EqualTo(later.UtcDateTime));
            Assert.That(copy.CreatedBy, Is.EqualTo(User));
        });
    }
}
