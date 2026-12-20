using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Storage.Persistence;
using Tcms.Tenancy;
using Tcms.Tenancy.Persistence;

namespace Tcms.Storage.UnitTests;

/// <summary>
/// The typed reads: their predicates over objects, and their SQL over the real model — never a database, which is
/// the integration lane's.
/// </summary>
[TestFixture]
public sealed class AttachmentQueriesTests : TempRoot
{
    private static readonly Guid Acme = Guid.Parse("0193f000-0000-7000-8000-00000000c001");
    private static readonly Guid Product = Guid.Parse("0193f000-0000-7000-8000-00000000d001");
    private static readonly Guid CaseA = Guid.Parse("0193f000-0000-7000-8000-0000000000e1");
    private static readonly Guid CaseB = Guid.Parse("0193f000-0000-7000-8000-0000000000e2");
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    private static readonly BlobFacts Written = new(1, "checksum");

    private static BlobUpload Upload() => new("f", "text/plain", 1, Stream.Null);

    private static Guid Id(int n) => Guid.Parse($"0193f000-0000-7000-8000-{n:D12}");

    private static IQueryable<Attachment> Rows() => new[]
    {
        Attachment.ForCase(Id(1), Acme, Product, CaseA, "k1", Upload(), Written, null, Now.AddMinutes(2)),
        Attachment.ForCase(Id(2), Acme, Product, CaseA, "k2", Upload(), Written, null, Now),
        Attachment.ForCase(Id(3), Acme, Product, CaseB, "k3", Upload(), Written, null, Now.AddMinutes(1)),
        Attachment.ForExecution(Id(4), Acme, Product, CaseA, "k4", Upload(), Written, null, Now),
    }.AsQueryable();

    [Test]
    public void Should_ReturnTheOwnersRowsOldestFirst_When_SeveralOwnersAreAskedFor()
    {
        var found = Rows().OwnedBy(AttachmentOwner.Case, [CaseA, CaseB]).Select(row => row.Id);

        Assert.That(found, Is.EqualTo(new[] { Id(2), Id(3), Id(1) }));
    }

    [Test]
    public void Should_BreakATieByTheId_When_TwoWereAttachedAtOneInstant()
    {
        var rows = new[]
        {
            Attachment.ForCase(Id(6), Acme, Product, CaseA, "k6", Upload(), Written, null, Now),
            Attachment.ForCase(Id(5), Acme, Product, CaseA, "k5", Upload(), Written, null, Now),
        }.AsQueryable();

        var found = rows.OwnedBy(AttachmentOwner.Case, [CaseA]).Select(row => row.Id);

        Assert.That(found, Is.EqualTo(new[] { Id(5), Id(6) }), "a version-7 id is creation order within one instant");
    }

    [Test]
    public void Should_ReturnNothing_When_NoOwnerIsAskedFor()
    {
        Assert.That(Rows().OwnedBy(AttachmentOwner.Case, []), Is.Empty);
    }

    [Test]
    public void Should_IgnoreAnotherOwnerTypesRow_When_TheIdsMatch()
    {
        var found = Rows().OwnedBy(AttachmentOwner.Execution, [CaseA]).Select(row => row.Id);

        Assert.That(found, Is.EqualTo(new[] { Id(4) }));
    }

    [TestCase(1, true)]
    [TestCase(3, false)]
    [TestCase(4, false)]
    public void Should_FindTheRowOnlyUnderItsOwnOwner_When_OneAttachmentIsAskedFor(int row, bool found)
    {
        Assert.That(Rows().OwnedById(AttachmentOwner.Case, CaseA, Id(row)).Any(), Is.EqualTo(found));
    }

    [Test]
    public void Should_TranslateWithTheCompanyFilter_When_RunAgainstTheModel()
    {
        using var provider = StorageServices.Build(StorageServices.Roots(Root));
        using var scope = provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<CompanyContext>().EnterCompany(Acme);
        var attachments = scope.ServiceProvider.GetRequiredService<TcmsDbContext>().Set<Attachment>();

        var sql = attachments.OwnedBy(AttachmentOwner.Case, [CaseA]).ToQueryString();

        Assert.Multiple(() =>
        {
            Assert.That(sql, Does.Contain("a.company_id = @"), "the company filter applies to attachment");
            Assert.That(sql, Does.Contain("a.owner_type = @"));
            Assert.That(sql, Does.Contain("ORDER BY a.created_at, a.id"));
        });
    }
}
