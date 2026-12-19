using Microsoft.EntityFrameworkCore;

namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>ClassificationValue</c>'s factory and mutators. The path label comes from the id, never the name: a name
/// with no ASCII letter (<c>支付</c>) is no valid ltree label, and a rename must not rewrite a subtree.
/// </summary>
public sealed partial class ClassificationValue
{
    /// <param name="companyId">The open company, never a request value.</param>
    /// <param name="parentPath">The parent's path, or null for a root value.</param>
    public static ClassificationValue Create(
        Guid id, Guid companyId, Guid dimensionId, Guid? parentId, string? parentPath, string name, string? color, int position)
    {
        var label = LabelOf(id);
        return new ClassificationValue
        {
            Id = id,
            CompanyId = companyId,
            DimensionId = dimensionId,
            ParentId = parentId,
            Path = new LTree(parentPath is null ? label : $"{parentPath}.{label}"),
            Name = name,
            Color = color,
            Position = position,
        };
    }

    /// <summary><c>v</c> and the id's 32 hex digits — the Java's label.</summary>
    public static string LabelOf(Guid id) => $"v{id:N}";

    public void Rename(string name, string? color)
    {
        Name = name;
        Color = color;
    }

    public void Retire(DateTimeOffset at) => DeletedAt = at.UtcDateTime;
}
