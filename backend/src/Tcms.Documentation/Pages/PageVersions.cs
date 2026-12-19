using Microsoft.EntityFrameworkCore;
using Tcms.Documentation.Persistence;
using Tcms.Http;
using Tcms.Tenancy.Persistence;
using DocPageRow = Tcms.Documentation.Persistence.DocPage;

namespace Tcms.Documentation.Pages;

/// <summary>
/// The Java <c>PageVersions</c>. Versions are added to the caller's unit of work, so they commit with the write that made them.
/// </summary>
internal sealed class PageVersions(TcmsDbContext db, IIdGenerator ids)
{
    /// <summary>Version 1 of a page being created.</summary>
    public void AddInitial(DocPageRow page, IEnumerable<DocBlock> blocks, Guid authorId, DateTimeOffset now) =>
        Add(page, 1, PageSnapshot.Of(page.Title, blocks), authorId, now);

    /// <summary>The next version of an edited page, unless its title and blocks are what the latest one already holds.</summary>
    public async Task RecordEditAsync(
        DocPageRow page, IEnumerable<DocBlock> blocks, Guid authorId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var snapshot = PageSnapshot.Of(page.Title, blocks);
        var latest = await db.Set<DocPageVersion>()
            .Where(version => version.PageId == page.Id)
            .OrderByDescending(version => version.VersionNo)
            .Select(version => version.ContentHash)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest != snapshot.Hash)
        {
            Add(page, page.AdvanceVersion(), snapshot, authorId, now);
        }
    }

    private void Add(DocPageRow page, int versionNo, PageSnapshot snapshot, Guid authorId, DateTimeOffset now) =>
        db.Add(DocPageVersion.Of(ids.NewId(), page.CompanyId, page.Id, versionNo, snapshot.Json, snapshot.Hash, authorId, now));
}
