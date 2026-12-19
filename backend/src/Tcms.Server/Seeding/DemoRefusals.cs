namespace Tcms.Server.Seeding;

/// <summary>How a refused fixture element reads in the report.</summary>
public static class DemoRefusals
{
    /// <summary>A validation refusal's fields and sentences, in the shape the Java printed its map.</summary>
    public static string Fields(IReadOnlyDictionary<string, IReadOnlyList<string>> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        return $"{{{string.Join(", ", errors.Select(error => $"{error.Key}=[{string.Join(", ", error.Value)}]"))}}}";
    }
}
