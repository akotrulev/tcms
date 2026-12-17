using System.Text.Json;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// The property names of a response body exactly as served. A typed read cannot tell a member sent as <c>null</c> from one
/// left out, and the contract's <c>required</c> arrays are about the key being there: the Java tests asserted both on the
/// raw document, so these do too.
/// </summary>
public sealed class ServedJson(string body)
{
    /// <summary>The root object's property names.</summary>
    public IReadOnlyList<string> Names() => Read(root => root.EnumerateObject().Select(property => property.Name).ToList());

    /// <summary>The root object's property names whose value is JSON <c>null</c>.</summary>
    public IReadOnlyList<string> NullNames() =>
        Read(root => root.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Null)
            .Select(property => property.Name)
            .ToList());

    /// <summary>Every property name on any object of the root array.</summary>
    public IReadOnlyList<string> ItemNames() =>
        Read(root => root.EnumerateArray().SelectMany(item => item.EnumerateObject()).Select(property => property.Name).Distinct().ToList());

    /// <summary>Every property name on any object inside the <paramref name="member"/> array of any object of the root array.</summary>
    public IReadOnlyList<string> NestedItemNames(string member) =>
        Read(root => root.EnumerateArray()
            .SelectMany(item => item.GetProperty(member).EnumerateArray())
            .SelectMany(nested => nested.EnumerateObject())
            .Select(property => property.Name)
            .Distinct()
            .ToList());

    /// <summary>The property names of the first object of the root array whose <c>key</c> is <paramref name="key"/>.</summary>
    public IReadOnlyList<string> NamesOfItemKeyed(string key) =>
        Read(root => root.EnumerateArray()
            .First(item => item.GetProperty("key").GetString() == key)
            .EnumerateObject()
            .Select(property => property.Name)
            .ToList());

    /// <summary>The property names of the object at <paramref name="member"/> on the first item of the root's <paramref name="arrayMember"/> array.</summary>
    public IReadOnlyList<string> NamesOfFirst(string arrayMember, string member) =>
        Read(root => root.GetProperty(arrayMember)[0].GetProperty(member).EnumerateObject().Select(property => property.Name).ToList());

    private T Read<T>(Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(body);
        return read(document.RootElement);
    }
}
