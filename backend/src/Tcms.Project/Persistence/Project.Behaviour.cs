namespace Tcms.Project.Persistence;

/// <summary>
/// The Java <c>Project</c>'s factory and mutators. The key never changes after creation; archiving is a mark, not a lock:
/// an archived project still takes writes (plan §6t "suspend, never delete").
/// </summary>
public sealed partial class Project
{
    /// <summary>The eight colour tokens a key chip may be drawn in, <c>project-1</c> … <c>project-8</c> (plan 023 D17).</summary>
    public static readonly IReadOnlyList<string> Colors = Enumerable.Range(1, 8).Select(n => $"project-{n}").ToArray();

    public bool IsArchived => ArchivedAt is not null;

    /// <param name="companyId">The open company, never a request value.</param>
    public static Project Create(Guid id, Guid companyId, string key, string name, string? description, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            Key = key,
            Name = name,
            Description = description,
            Color = DefaultColorFor(key),
            CreatedAt = now.UtcDateTime,
            UpdatedAt = now.UtcDateTime,
        };

    /// <summary>
    /// The colour a project gets when its create names none: deterministic from the key, so one key draws one colour in every
    /// company — the Java <c>Math.floorMod(key.hashCode(), 8)</c>, with Java's <c>String.hashCode</c>.
    /// </summary>
    public static string DefaultColorFor(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var hash = 0;
        foreach (var unit in key)
        {
            hash = unchecked((31 * hash) + unit);
        }

        var index = ((hash % Colors.Count) + Colors.Count) % Colors.Count;
        return Colors[index];
    }

    /// <summary>The client this project is for, or null for internal work (D1).</summary>
    public void AttachClient(Guid? clientId) => ClientId = clientId;

    /// <summary>
    /// <see cref="AttachClient"/> on a stored row: a change takes the next <c>lock_version</c>, and the client the project already
    /// has changes nothing, as the Java's dirty check did.
    /// </summary>
    public void MoveToClient(Guid? clientId)
    {
        if (ClientId == clientId)
        {
            return;
        }

        AttachClient(clientId);
        LockVersion++;
    }

    public void Recolor(string color)
    {
        Color = color;
        LockVersion++;
    }

    public void Archive(DateTimeOffset now)
    {
        ArchivedAt = now.UtcDateTime;
        LockVersion++;
    }

    public void Unarchive()
    {
        ArchivedAt = null;
        LockVersion++;
    }
}
