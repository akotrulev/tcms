using TestCase = Tcms.Repository.Persistence.TestCase;
using TestStep = Tcms.Repository.Persistence.TestStep;
using Microsoft.EntityFrameworkCore;
using Tcms.Http.Contract;
using Tcms.Repository.Persistence;
using Tcms.Repository.Suites;
using Tcms.Tenancy.Persistence;

namespace Tcms.Repository.Cases;

/// <summary>
/// The tags in use in a project and how many live cases carry each, most used first — the Java <c>TagService</c>. There is no
/// vocabulary: a tag exists because a case carries it, so this is the one list a tag picker can offer.
/// </summary>
internal sealed class TagService(TcmsDbContext db, ProjectScope scope)
{
    public async Task<IReadOnlyList<TagUsage>?> FindTagsInUseAsync(Guid userId, Guid projectId, CancellationToken cancellationToken)
    {
        if (!await scope.IsVisibleAsync(userId, projectId, cancellationToken))
        {
            return null;
        }

        var usage = await db.Set<CaseTag>().AsNoTracking()
            .Join(
                db.Set<TestCase>().Where(row => row.ProjectId == projectId && row.DeletedAt == null),
                tag => tag.CaseId,
                row => row.Id,
                (tag, row) => new { tag.Tag, row.Id })
            .GroupBy(pair => pair.Tag)
            .Select(group => new { Tag = group.Key, CaseCount = group.Count() })
            .OrderByDescending(entry => entry.CaseCount).ThenBy(entry => entry.Tag)
            .ToListAsync(cancellationToken);
        return [.. usage.Select(entry => new TagUsage(entry.CaseCount, entry.Tag))];
    }
}
