using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tcms.Assist;

/// <summary>
/// The only credential of <c>/assist/gateway/**</c>: the configured secret as a bearer. These routes are public to the session
/// middleware, so a mapping without this filter would be open. Anything else is a bodiless <c>401</c>.
/// </summary>
internal sealed class GatewaySecretGate : IEndpointFilter
{
    private const string Bearer = "Bearer ";

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var secret = http.RequestServices.GetRequiredService<IOptions<AssistOptions>>().Value.GatewaySecret;
        return Matches(http.Request.Headers.Authorization.ToString(), secret)
            ? next(context)
            : ValueTask.FromResult<object?>(Results.Unauthorized());
    }

    /// <summary>Compared as digests in constant time, so neither the length nor a matching prefix shows.</summary>
    internal static bool Matches(string header, string? secret) =>
        !string.IsNullOrEmpty(secret)
        && header.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase)
        && CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(header[Bearer.Length..])), SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
}
