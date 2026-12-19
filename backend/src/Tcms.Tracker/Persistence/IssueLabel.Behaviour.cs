namespace Tcms.Tracker.Persistence;

/// <summary>The writers of the Java <c>IssueLabel</c>. The table has no lock column: a rename is the last write.</summary>
public sealed partial class IssueLabel
{
    internal static IssueLabel Create(
        Guid id, Guid companyId, Guid projectId, string name, string color, Guid createdBy, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Name = name,
            Color = color,
            CreatedBy = createdBy,
            CreatedAt = now.UtcDateTime,
        };

    internal void Redefine(string name, string color)
    {
        Name = name;
        Color = color;
    }
}
