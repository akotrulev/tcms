using Tcms.Http.Contract;
using Tcms.Storage;

namespace Tcms.Identity;

/// <summary>The storage figures as they are served: the largest first, then by name, then by id, so two reads agree.</summary>
internal static class StorageUsageViews
{
    public static CompanyStorage Company(IReadOnlyList<ProjectBytes> projects, IReadOnlyDictionary<Guid, string> names) =>
        new(
            projects
                .Select(project => new Projects2(project.Bytes, names[project.ProjectId], project.ProjectId))
                .OrderByDescending(project => project.Bytes)
                .ThenBy(project => project.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(project => project.ProjectId)
                .ToList(),
            projects.Sum(project => project.Bytes));

    public static SystemStorage Instance(IReadOnlyList<Companies> companies, IDiskSpace disk, int warnFreePercent) =>
        new(
            companies
                .OrderByDescending(company => company.Bytes)
                .ThenBy(company => company.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(company => company.CompanyId)
                .ToList(),
            disk.FreeBytes,
            disk.TotalBytes,
            disk.IsBelow(warnFreePercent));
}
