using System.Text.Json;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>A contract record from only the members a test reads: the rest take their defaults.</summary>
internal static class Views
{
    private static readonly JsonSerializerOptions Camel = new(JsonSerializerDefaults.Web);

    public static T Of<T>(object members) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(members, Camel), Camel)
        ?? throw new InvalidOperationException($"No {typeof(T).Name} came out");
}
