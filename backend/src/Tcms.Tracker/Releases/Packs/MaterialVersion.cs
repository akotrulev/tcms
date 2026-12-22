using System.Security.Cryptography;
using System.Text.Json;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>
/// The version of an issue's material: an entry written from another one says that the issue changed. Pure. Comments and
/// excerpts are taken as sets, and a description that is missing is the same as an empty one.
/// </summary>
internal static class MaterialVersion
{
    public static string Of(MaterialSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var canonical = source with
        {
            Description = source.Description ?? string.Empty,
            Comments = source.Comments.OrderBy(comment => comment.Id).ToList(),
            Tasks = source.Tasks.Select(task => task with { Description = task.Description ?? string.Empty }).ToList(),
            Excerpts = source.Excerpts.Where(excerpt => !string.IsNullOrWhiteSpace(excerpt))
                .Order(StringComparer.Ordinal)
                .ToList(),
        };
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical)));
    }
}
