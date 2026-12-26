using Microsoft.AspNetCore.Http;

namespace Tcms.Tenancy.Persistence;

/// <summary>
/// Begins <see cref="RequestConnection"/> for an authenticated request, and gives the connection back before the request
/// body is read, when the response starts, and at the end however the request ends. It runs after authentication, which
/// entered the company. An anonymous request keeps nothing, so a stranger cannot make the server hold a connection.
/// </summary>
internal sealed class RequestConnectionMiddleware(RequestConnection connection) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (context.User.Identity is not { IsAuthenticated: true })
        {
            await next(context);
            return;
        }

        var body = context.Request.Body;
        context.Request.Body = new ReleasingRequestBody(body, connection);
        context.Response.OnStarting(static state => ((RequestConnection)state).EndAsync(), connection);
        connection.Begin();
        try
        {
            await next(context);
        }
        finally
        {
            context.Request.Body = body;
            await connection.EndAsync();
        }
    }
}
