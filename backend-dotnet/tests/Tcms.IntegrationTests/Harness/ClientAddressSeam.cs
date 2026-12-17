using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// Gives an in-process request the client address a test names in <see cref="HeaderName"/> — what the Java tests
/// did with <c>MockHttpServletRequest.setRemoteAddr</c>. The test server connects no socket, so without the header a
/// request has no address, which the limits read as "unknown". Runs ahead of the host's own pipeline.
/// </summary>
public sealed class ClientAddressSeam : IStartupFilter
{
    public const string HeaderName = "X-Test-Client-Address";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, following) =>
        {
            if (context.Request.Headers.TryGetValue(HeaderName, out var address)
                && IPAddress.TryParse(address.ToString(), out var parsed))
            {
                context.Connection.RemoteIpAddress = parsed;
                context.Request.Headers.Remove(HeaderName);
            }

            await following(context);
        });
        next(app);
    };
}
