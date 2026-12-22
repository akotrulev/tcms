using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;

namespace Tcms.Identity.UnitTests;

/// <summary>Which credential may reach an operation at all, before any permission (plan 039).</summary>
[TestFixture]
public sealed class CredentialEndpointsTests
{
    [TestCase(false, null, 200)]
    [TestCase(false, TcmsClaims.Token, 403)]
    [TestCase(true, null, 200)]
    [TestCase(true, TcmsClaims.Token, 200)]
    [TestCase(true, TcmsClaims.Assistant, 403)]
    public async Task Should_AnswerByTheCredential(bool assistantOnly, string? claim, int expected)
    {
        await using var app = WebApplication.CreateBuilder().Build();
        var route = app.MapPost("/probe", () => Results.Ok());
        _ = assistantOnly ? route.RefuseAssistantCredential() : route.RequireSession();
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Single();
        await using var scope = app.Services.CreateAsyncScope();
        using var body = new MemoryStream();
        var http = new DefaultHttpContext
        {
            RequestServices = scope.ServiceProvider,
            User = new ClaimsPrincipal(new ClaimsIdentity(claim is null ? [] : [new Claim(claim, "x")])),
        };
        http.Response.Body = body;

        await endpoint.RequestDelegate!(http);

        Assert.That(http.Response.StatusCode, Is.EqualTo(expected));
    }
}
