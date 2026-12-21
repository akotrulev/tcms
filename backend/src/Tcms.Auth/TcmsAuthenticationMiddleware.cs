using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Tcms.Auth.Limits;

namespace Tcms.Auth;

/// <summary>
/// Authenticates every request through the default scheme, then denies by default: an anonymous request to anything but
/// <see cref="PublicRoutes"/> is answered <c>401</c> with no body, before routing — so the refusal says nothing about which
/// paths exist (plan 025 D33). A presented session that failed is <c>401</c> on any route, as the Java resource server
/// answered it, with <c>WWW-Authenticate</c> naming the remedy and not the cause. A GitHub delivery (plan 038) and the AI
/// gateway's routes (plan 039) are the exceptions: each brings its own credential, so a request there is never authenticated and a
/// session or token it carries is neither used nor refused.
/// </summary>
/// <remarks>
/// No body on either: the contract's <c>Unauthorized</c> declares none, and a body would tell the four causes apart. The
/// container's status pages are switched off for the response, since they would otherwise write one for a path no
/// endpoint matched. Every refusal is logged through <see cref="AbuseLog"/>.
/// </remarks>
internal sealed class TcmsAuthenticationMiddleware(AbuseLog abuse) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (PublicRoutes.CarriesItsOwnCredential(context.Request.Path))
        {
            await next(context);
            return;
        }

        var result = await context.AuthenticateAsync();
        if (result is { Succeeded: true, Principal: { } principal })
        {
            context.User = principal;
        }
        else if (result.Failure is not null)
        {
            abuse.AuthFailed(context, PublicRoute.Of(context.Request).Route, "invalid_session");
            context.Response.Headers[HeaderNames.WWWAuthenticate] = "Bearer error=\"invalid_token\"";
            Refuse(context);
            return;
        }
        else if (!PublicRoutes.IsPublic(context.Request))
        {
            abuse.AuthFailed(context, PublicRoute.Of(context.Request).Route, "unauthenticated");
            Refuse(context);
            return;
        }

        await next(context);
    }

    private static void Refuse(HttpContext context)
    {
        if (context.Features.Get<IStatusCodePagesFeature>() is { } pages)
        {
            pages.Enabled = false;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
    }
}
