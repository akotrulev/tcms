using Microsoft.Extensions.DependencyInjection;
using Tcms.IntegrationTests.Acceptance.Media;
using Tcms.IntegrationTests.Harness;
using Tcms.Tenancy.Jobs;
using Tcms.Tracker.Attachments;

namespace Tcms.IntegrationTests.Tracker;

/// <summary>
/// Plan 035 TP-061 over the real engine: one pass, driven as the job drives it, takes every company's expired drafts, rows and
/// bytes, and leaves the younger draft and the claimed file — one claimed while the pass runs included.
/// </summary>
/// <remarks>
/// The claim is raced against one company's sweep: a whole pass visits companies one at a time, oldest first, so reaching
/// this test's company inside the lock's deadline would depend on how many companies the database holds.
/// <para>A database of its own: a whole pass takes the expired drafts of every company, which on the run's database are
/// other fixtures' rows, and visits each of the thousands of companies the run seeds.</para>
/// </remarks>
[TestFixture]
[OwnDatabase]
public sealed class DraftSweepTests : MediaTest
{
    private DateTimeOffset DaysAgo(int minutesShort) => Suite.App.Time.GetUtcNow() - TimeSpan.FromMinutes(24 * 60 - minutesShort);

    private Task SweepAsync() => Suite.App.Services.GetRequiredService<IDraftSweepPass>().RunAsync(Cancellation);

    private Task SweepWorldCompanyAsync() => Suite.App.Services.GetRequiredService<CompanyJobScope>().RunInCompanyAsync(
        World.Company, (services, token) => services.GetRequiredService<IssueFiles>().SweepDraftsAsync(token), Cancellation);

    [Test]
    public async Task Should_TakeEveryCompanysExpiredDraftsAndTheirBytes_When_ThePassRuns()
    {
        var key = await Flow.IssueAsync(World.Member.Session);
        var young = await Flow.DraftAsync(World.Member.Session);
        var old = await Flow.DraftAsync(World.Member.Session);
        var claimed = await Flow.AttachedAsync(World.Member.Session, key);
        var umbras = await Flow.UmbraDraftAsync();
        await Seed.AttachmentCreatedAtAsync(World.Company, young.Id, DaysAgo(1), Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.Company, old.Id, DaysAgo(-1), Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.Company, claimed.Id, DaysAgo(-48 * 60), Cancellation);
        await Seed.AttachmentCreatedAtAsync(World.UmbraCompany, umbras, DaysAgo(-1), Cancellation);
        var stored = (await MediaRows.AttachmentsAsync(World.Company, Cancellation))
            .Concat(await MediaRows.AttachmentsAsync(World.UmbraCompany, Cancellation))
            .ToDictionary(row => row.Id, row => row.StorageKey);

        await SweepAsync();

        var left = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Select(row => row.Id).ToList();
        var umbraLeft = await MediaRows.AttachmentsAsync(World.UmbraCompany, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(left, Is.EquivalentTo(new[] { young.Id, claimed.Id }));
            Assert.That(umbraLeft, Is.Empty);
            Assert.That(
                new[] { old.Id, umbras }.Select(id => Blobs.Exists(stored[id])), Is.All.False, "the expired drafts' bytes");
            Assert.That(
                new[] { young.Id, claimed.Id }.Select(id => Blobs.Exists(stored[id])), Is.All.True, "the kept files' bytes");
        });
    }

    [Test]
    public async Task Should_KeepTheFileAndItsBytes_When_ItIsClaimedWhileThePassRuns()
    {
        var draft = await Flow.DraftAsync(World.Member.Session);
        await Seed.AttachmentCreatedAtAsync(World.Company, draft.Id, DaysAgo(-1), Cancellation);
        var storageKey = (await MediaRows.AttachmentsAsync(World.Company, Cancellation)).Single().StorageKey;
        await using var claim = await RunRowLock.HoldAsync(
            Suite.OwnerConnectionString, World.Company, draft.Id,
            "UPDATE attachment SET owner_type = 'ISSUE', owner_id = id WHERE id = @run", Cancellation);

        var sweep = SweepWorldCompanyAsync();
        await claim.AwaitWaitersAsync(1, sweep, Cancellation);
        await claim.CommitAsync(Cancellation);
        await sweep;

        var left = await MediaRows.AttachmentsAsync(World.Company, Cancellation);
        Assert.Multiple(() =>
        {
            Assert.That(left.Select(row => row.Id), Is.EqualTo(new[] { draft.Id }));
            Assert.That(Blobs.Exists(storageKey), Is.True, "the claimed file's bytes");
        });
    }
}
