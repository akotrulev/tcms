namespace Tcms.Identity.Persistence;

/// <summary>
/// The Java <c>Team</c>'s factory and its one mutator. The name, description and parent are validated by
/// <see cref="TeamEdit"/> before they reach here; the parent edge is org-chart structure only, never a permission edge.
/// </summary>
public sealed partial class Team
{
    /// <param name="companyId">The open company, never a request value.</param>
    public static Team Create(Guid id, Guid companyId, string name, string? description, Guid? parentTeamId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            Name = name,
            Description = description,
            ParentTeamId = parentTeamId,
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>A whole-team edit: a PUT carrying a null parent detaches the team to the root.</summary>
    public void ApplyEdit(string name, string? description, Guid? parentTeamId, DateTimeOffset now)
    {
        Name = name;
        Description = description;
        ParentTeamId = parentTeamId;
        UpdatedAt = now.UtcDateTime;
        LockVersion++;
    }
}
