using System.Text.Json;

namespace Tcms.Http;

/// <summary>
/// A <c>PATCH</c> body, bound <em>and</em> asked which members it carried. A bound record gives an
/// absent member and an explicit <c>null</c> the same value, which once turned <c>{"title":"x"}</c> into
/// a rename that emptied every other field; this keeps the body so <see cref="Has"/> can tell them apart.
/// </summary>
/// <remarks>
/// Top-level members only: every nested shape in this API is a list, and a list has its own empty
/// spelling (<c>[]</c>). An empty body is <c>{}</c> and means "change nothing".
/// </remarks>
public sealed record PatchBody(JsonElement Body)
{
    /// <summary>Whether the caller sent <paramref name="member"/> at all — including as <c>null</c>.</summary>
    public bool Has(string member) =>
        Body.ValueKind == JsonValueKind.Object && Body.TryGetProperty(member, out _);

    /// <summary>Every member the caller sent, in wire order.</summary>
    public IReadOnlyList<string> Members() =>
        Body.ValueKind == JsonValueKind.Object
            ? Body.EnumerateObject().Select(member => member.Name).ToList()
            : [];

    /// <summary>The body as the endpoint's own request record, read with <see cref="TcmsJson.Options"/>.</summary>
    /// <exception cref="MalformedBodyException">The body cannot be read as <typeparamref name="T"/>; the
    /// endpoint answers it with a 400 <c>Problem</c>.</exception>
    public T As<T>()
    {
        try
        {
            return Body.Deserialize<T>(TcmsJson.Options) ?? throw new MalformedBodyException();
        }
        catch (JsonException unreadable)
        {
            throw new MalformedBodyException(unreadable);
        }
    }
}
