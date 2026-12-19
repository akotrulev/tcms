using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Tcms.Http.UnitTests;

/// <summary>Runs a result against a bare <see cref="HttpContext"/> and reads back what it wrote.</summary>
internal static class ProblemJson
{
    public static async Task<(HttpResponse Response, JsonElement Body)> ExecuteAsync(IResult result)
    {
        var httpContext = new DefaultHttpContext { Response = { Body = new MemoryStream() } };
        await result.ExecuteAsync(httpContext);
        httpContext.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(httpContext.Response.Body);
        return (httpContext.Response, document.RootElement.Clone());
    }

    public static JsonElement Serialize<T>(T value) =>
        JsonSerializer.SerializeToElement(value, TcmsJson.Options);

    public static IReadOnlyList<string> MemberNames(JsonElement body) =>
        body.EnumerateObject().Select(member => member.Name).ToList();
}
