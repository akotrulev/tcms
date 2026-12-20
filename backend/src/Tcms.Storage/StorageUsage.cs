using Microsoft.EntityFrameworkCore;
using Tcms.Storage.Persistence;
using Tcms.Tenancy.Persistence;

namespace Tcms.Storage;

/// <summary>
/// The bytes on record in the company the scope has open, drafts included, summed from <c>attachment.size_bytes</c>. It can see no other
/// company's: an instance-wide figure takes one scope per company.
/// </summary>
public sealed class StorageUsage(TcmsDbContext db)
{
    public async Task<IReadOnlyList<ProjectBytes>> ByProjectAsync(CancellationToken cancellationToken) =>
        await db.Set<Attachment>()
            .GroupBy(attachment => attachment.ProjectId)
            .Select(files => new ProjectBytes(files.Key, files.Sum(file => file.SizeBytes)))
            .ToListAsync(cancellationToken);

    public Task<long> TotalAsync(CancellationToken cancellationToken) =>
        db.Set<Attachment>().SumAsync(attachment => attachment.SizeBytes, cancellationToken);
}
