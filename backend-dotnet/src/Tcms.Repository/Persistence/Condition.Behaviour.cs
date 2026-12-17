using System.Text.Json;
using Tcms.Repository.Conditions;

namespace Tcms.Repository.Persistence;

/// <summary>
/// The Java <c>Condition</c>'s factories and mutator. <see cref="LockVersion"/> moves with every edit, as the Java <c>@Version</c> did, so an
/// <c>If-Match</c> can fail. A created entry starts at 0 and counts nothing, since nothing can attach an entry made in the same transaction.
/// </summary>
public sealed partial class Condition
{
    internal static Condition Create(Guid id, Guid companyId, Guid projectId, ConditionEdit edit, Guid? authorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        return new Condition
        {
            Id = id,
            CompanyId = companyId,
            ProjectId = projectId,
            Title = edit.Title,
            Type = edit.Type.ToString(),
            Body = JsonSerializer.Serialize(edit.Body),
            CreatedAt = now.UtcDateTime,
            CreatedBy = authorId,
            UpdatedAt = now.UtcDateTime,
            UpdatedBy = authorId,
        };
    }

    /// <summary>An entry the <c>.feature</c> import owns: an ordinary condition whose <paramref name="importedKey"/> is provenance, not a kind.</summary>
    internal static Condition CreateImported(
        Guid id, Guid companyId, Guid projectId, ConditionEdit edit, string importedKey, Guid? authorId, DateTimeOffset now)
    {
        var created = Create(id, companyId, projectId, edit, authorId, now);
        created.ImportedKey = importedKey;
        return created;
    }

    internal void ApplyEdit(ConditionEdit edit, Guid? editorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        Title = edit.Title;
        Type = edit.Type.ToString();
        Body = JsonSerializer.Serialize(edit.Body);
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = editorId;
        LockVersion++;
    }
}
