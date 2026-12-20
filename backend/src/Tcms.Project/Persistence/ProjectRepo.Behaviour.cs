namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ProjectRepo</c>'s factory and its one mutator. Every value arrives validated by
/// <see cref="ProjectRepoService"/>: present, trimmed and under its ceiling.
/// </summary>
public sealed partial class ProjectRepo
{
    /// <param name="companyId">The open company, never a request value.</param>
    public static ProjectRepo Add(
        Guid id, Guid companyId, Guid projectId, int position, ProjectRepoValues values, Guid actorId, DateTimeOffset now)
    {
        var created = new ProjectRepo
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Position = position,
            CreatedAt = now.UtcDateTime,
            CreatedBy = actorId,
        };
        created.Apply(values, actorId, now);
        return created;
    }

    public void Apply(ProjectRepoValues values, Guid actorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(values);
        Name = values.Name;
        Url = values.Url;
        DefaultBranch = values.DefaultBranch;
        Subdirectory = values.Subdirectory;
        BuildCommand = values.BuildCommand;
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
    }

    /// <summary>The stack this repository ships in, or none. A hint: the issue's own stack is what counts.</summary>
    public void Restack(Guid? stackId, Guid actorId, DateTimeOffset now)
    {
        StackId = stackId;
        UpdatedBy = actorId;
        UpdatedAt = now.UtcDateTime;
    }
}
