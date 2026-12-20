using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tcms.Http.Contract;
using Tcms.Storage;
using Tcms.Tenancy.Jobs;
using Tcms.Tenancy.Persistence;
using ProjectEntity = Tcms.Project.Persistence.Project;

namespace Tcms.Identity;

/// <summary>The two storage reads (plan 035): a company's files project by project, and every company's against the disk they are on.</summary>
internal sealed class StorageUsageService(
    TcmsDbContext db, StorageUsage usage, CompanyJobScope companies, IDiskSpace disk, IOptions<StorageOptions> options)
{
    public async Task<CompanyStorage> CompanyAsync(CancellationToken cancellationToken)
    {
        var projects = await usage.ByProjectAsync(cancellationToken);
        var ids = projects.Select(project => project.ProjectId).ToList();
        var names = await db.Set<ProjectEntity>().AsNoTracking()
            .Where(project => ids.Contains(project.Id))
            .ToDictionaryAsync(project => project.Id, project => project.Name, cancellationToken);
        return StorageUsageViews.Company(projects, names);
    }

    /// <summary>
    /// One company at a time, each in a scope of its own: <c>attachment</c> is under forced row-level security, and the
    /// application role has no way past it (plan 035 D12).
    /// </summary>
    public async Task<SystemStorage> InstanceAsync(CancellationToken cancellationToken)
    {
        var all = await db.Set<Company>().AsNoTracking()
            .Select(company => new { company.Id, Name = company.DisplayName })
            .ToListAsync(cancellationToken);
        var sizes = new List<Companies>(all.Count);
        foreach (var company in all)
        {
            await companies.RunInCompanyAsync(
                company.Id,
                async (services, cancellation) => sizes.Add(new Companies(
                    await services.GetRequiredService<StorageUsage>().TotalAsync(cancellation), company.Id, company.Name)),
                cancellationToken);
        }

        return StorageUsageViews.Instance(sizes, disk, options.Value.WarnFreePercent);
    }
}
