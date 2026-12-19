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

    /// <summary>The names of the properties holding JSON <c>null</c> on any object of the root array.</summary>
    public IReadOnlyList<string> NullItemNames() =>
        Read(root => root.EnumerateArray()
            .SelectMany(item => item.EnumerateObject())
            .Where(property => property.Value.ValueKind == JsonValueKind.Null)
            .Select(property => property.Name)
            .Distinct()
            .ToList());

    /// <summary>The property names every object of the root array carries.</summary>
    public IReadOnlyList<string> CommonItemNames() =>
        Read(root => root.EnumerateArray()
            .Select(item => item.EnumerateObject().Select(property => property.Name))
            .Aggregate((common, names) => common.Intersect(names))
            .ToList());

    /// <summary>The string at <paramref name="member"/>.<paramref name="inner"/> on each object of the root array, as served.</summary>
    public IReadOnlyList<string> ItemTexts(string member, string inner) =>
        Read(root => root.EnumerateArray().Select(item => item.GetProperty(member).GetProperty(inner).GetString()!).ToList());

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

    /// <summary>The property names of the object at <paramref name="member"/> of the root object.</summary>
    public IReadOnlyList<string> NamesAt(string member) =>
        Read(root => root.GetProperty(member).EnumerateObject().Select(property => property.Name).ToList());

    /// <summary>The property names of every object in the root's <paramref name="arrayMember"/> array, once each.</summary>
    public IReadOnlyList<string> ItemNamesIn(string arrayMember) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray().SelectMany(item => item.EnumerateObject()).Select(property => property.Name).Distinct().ToList());

    /// <summary>The property names of the object in the root's <paramref name="arrayMember"/> array whose <c>key</c> is <paramref name="key"/>.</summary>
    public IReadOnlyList<string> NamesOfItemKeyedIn(string arrayMember, string key) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray()
            .First(item => item.GetProperty("key").GetString() == key)
            .EnumerateObject()
            .Select(property => property.Name)
            .ToList());

    /// <summary>The names of the properties holding JSON <c>null</c> on the object in <paramref name="arrayMember"/> whose <c>key</c> is <paramref name="key"/>.</summary>
    public IReadOnlyList<string> NullNamesOfItemKeyedIn(string arrayMember, string key) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray()
            .First(item => item.GetProperty("key").GetString() == key)
            .EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Null)
            .Select(property => property.Name)
            .ToList());

    /// <summary>The names of the properties holding JSON <c>null</c> on the object at <paramref name="member"/> of the root object.</summary>
    public IReadOnlyList<string> NullNamesAt(string member) =>
        Read(root => root.GetProperty(member).EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Null)
            .Select(property => property.Name)
            .ToList());

    /// <summary>The property names of the object at <paramref name="member"/> of the object in <paramref name="arrayMember"/> whose <c>key</c> is <paramref name="key"/>.</summary>
    public IReadOnlyList<string> NamesOfMemberOfItemKeyedIn(string arrayMember, string key, string member) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray()
            .First(item => item.GetProperty("key").GetString() == key)
            .GetProperty(member)
            .EnumerateObject()
            .Select(property => property.Name)
            .ToList());

    /// <summary>The property names of the <paramref name="index"/>th object of the root's <paramref name="arrayMember"/> array.</summary>
    public IReadOnlyList<string> NamesOfElementAt(string arrayMember, int index) =>
        Read(root => root.GetProperty(arrayMember)[index].EnumerateObject().Select(property => property.Name).ToList());

    /// <summary>The names of the properties holding JSON <c>null</c> on the <paramref name="index"/>th object of the root's <paramref name="arrayMember"/> array.</summary>
    public IReadOnlyList<string> NullNamesOfElementAt(string arrayMember, int index) =>
        Read(root => root.GetProperty(arrayMember)[index].EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.Null)
            .Select(property => property.Name)
            .ToList());

    /// <summary>The property names of the object in the root's <paramref name="arrayMember"/> array whose <c>title</c> is <paramref name="title"/>.</summary>
    public IReadOnlyList<string> NamesOfElementTitledIn(string arrayMember, string title) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray()
            .First(item => item.GetProperty("title").GetString() == title)
            .EnumerateObject()
            .Select(property => property.Name)
            .ToList());

    /// <summary>The property names of every object inside the <paramref name="nested"/> arrays of the objects of the root's <paramref name="arrayMember"/> array, once each.</summary>
    public IReadOnlyList<string> NestedItemNamesIn(string arrayMember, string nested) =>
        Read(root => root.GetProperty(arrayMember).EnumerateArray()
            .SelectMany(item => item.GetProperty(nested).EnumerateArray())
            .SelectMany(inner => inner.EnumerateObject())
            .Select(property => property.Name)
            .Distinct()
            .ToList());

    /// <summary>
    /// The text of the root object's <paramref name="member"/>. For a body carrying members its contract type does not declare, such as
    /// the extension members on the plan document's two <c>409</c>s (plan 029 Q1).
    /// </summary>
    public string Text(string member) => Read(root => root.GetProperty(member).GetString() ?? string.Empty);

    /// <summary>The text of <paramref name="inner"/> on the object at <paramref name="member"/> of the root object.</summary>
    public string TextAt(string member, string inner) => Read(root => root.GetProperty(member).GetProperty(inner).GetString() ?? string.Empty);

    private T Read<T>(Func<JsonElement, T> read)
    {
        using var document = JsonDocument.Parse(body);
        return read(document.RootElement);
    }
}
