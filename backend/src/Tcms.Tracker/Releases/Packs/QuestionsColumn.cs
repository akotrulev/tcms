using System.Text.Json;
using Tcms.Http.Contract;

namespace Tcms.Tracker.Releases.Packs;

/// <summary>The codec of <c>release_pack_entry.questions</c>, and the only place that column's shape is known.</summary>
internal static class QuestionsColumn
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <exception cref="InvalidOperationException">The column does not hold this shape.</exception>
    public static IReadOnlyList<PackQuestion> Parse(string stored)
    {
        try
        {
            return JsonSerializer.Deserialize<List<PackQuestion>>(stored, Json) ?? [];
        }
        catch (JsonException unreadable)
        {
            throw new InvalidOperationException("release_pack_entry.questions does not hold this module's shape", unreadable);
        }
    }

    public static string ToJson(IReadOnlyList<PackQuestion> questions) => JsonSerializer.Serialize(questions, Json);
}
