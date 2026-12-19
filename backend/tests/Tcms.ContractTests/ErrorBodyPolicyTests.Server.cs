using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Server;

namespace Tcms.ContractTests;

/// <summary>
/// The server's half: every path that refuses, driven over a <see cref="TestServer"/> host composed as the server composes
/// its refusals, with endpoints of this test's own and no database. There is one refusal writer here where Spring had two
/// envelopes, so the Java's two comparisons of them are one rule: every path writes the same members.
/// </summary>
public sealed partial class ErrorBodyPolicyTests
{
    private const string FieldSentence = "Say what this is called.";

    private static readonly string[] EveryRefusal = ["type", "title", "status", "detail"];

    private static readonly string[] Accepts = ["*/*", "application/json"];

    private List<Refused> _refused = null!;

    [OneTimeSetUp]
    public async Task DriveEveryRefusalAsync()
    {
        var writers = Writers();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddTcmsHttp();
        builder.Services.AddTcmsRefusals();
        await using var app = builder.Build();
        app.UseTcmsRefusals();
        for (var index = 0; index < writers.Count; index++)
        {
            var refusal = writers[index].Refusal;
            app.MapGet($"/refusals/{index}", () => refusal);
        }

        app.MapGet("/throws", IResult () => throw new InvalidOperationException("relation \"app_user\" does not exist"));
        app.MapPost("/reads", (Dictionary<string, string> body) => Results.NoContent());
        await app.StartAsync();

        using var client = app.GetTestClient();
        var paths = writers
            .Select((writer, index) => (writer.Name, Method: HttpMethod.Get, Path: $"/refusals/{index}", Body: (Func<HttpContent?>)(() => null), writer.Optional))
            .Concat(
            [
                ("container page: no such path", HttpMethod.Get, "/no-such-path", () => null, []),
                ("container page: wrong method", HttpMethod.Delete, "/throws", () => null, []),
                ("exception handler: unhandled", HttpMethod.Get, "/throws", () => null, []),
                ("exception handler: unreadable body", HttpMethod.Post, "/reads", () => new StringContent("{", Encoding.UTF8, "application/json"), []),
                ("framework: wrong content type", HttpMethod.Post, "/reads", () => new StringContent("a", Encoding.UTF8, "text/plain"), []),
            ]);

        _refused = [];
        foreach (var (name, method, path, body, optional) in paths)
        {
            foreach (var accept in Accepts)
            {
                using var request = new HttpRequestMessage(method, path) { Content = body() };
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
                using var response = await client.SendAsync(request);
                _refused.Add(new Refused(
                    $"{name} (Accept: {accept})",
                    (int)response.StatusCode,
                    response.Content.Headers.ContentType?.ToString(),
                    Parse(await response.Content.ReadAsStringAsync()),
                    optional));
            }
        }
    }

    [Test]
    public void Should_AnswerProblemJson_When_AnyPathRefuses()
    {
        var others = _refused
            .Where(refused => refused.ContentType != ProblemJson
                || refused.Status < 400
                || refused.Body.GetProperty("status").GetInt32() != refused.Status)
            .Select(refused => $"{refused.Name}: {refused.Status} {refused.ContentType}");

        Assert.Multiple(() =>
        {
            Assert.That(_refused, Has.Count.GreaterThan(40), "the writers have stopped being driven");
            Assert.That(others, Is.Empty);
        });
    }

    [Test]
    public void Should_SendOnlyDeclaredMembers_When_AnyPathRefuses()
    {
        var declared = ProblemMembers();

        var undeclared = _refused.SelectMany(refused => refused.Members
            .Where(member => !declared.Contains(member) || RequestEchoMembers.Contains(member))
            .Select(member => $"{refused.Name}: {member}"));

        Assert.That(undeclared, Is.Empty, "a member on the wire no generated client has a name for");
    }

    [Test]
    public void Should_WriteTheSameMembers_When_AnyPathRefuses()
    {
        var different = _refused
            .Where(refused => !refused.Members.Order(StringComparer.Ordinal)
                .SequenceEqual(EveryRefusal.Concat(refused.Optional).Order(StringComparer.Ordinal)))
            .Select(refused => $"{refused.Name}: [{string.Join(", ", refused.Members)}]");

        Assert.That(different, Is.Empty, "one envelope is one shape: the four, plus what that refusal is about");
    }

    [Test]
    public void Should_NameThePermissionAndItsScope_When_A403IsAboutOne()
    {
        var forbidden = _refused.First(refused => refused.Optional.Contains("permission", StringComparer.Ordinal)).Body;

        Assert.Multiple(() =>
        {
            Assert.That(forbidden.GetProperty("permission").GetString(), Is.EqualTo("case:approve"));
            Assert.That(forbidden.GetProperty("scope").GetString(), Is.EqualTo("PROJECT"));
        });
    }

    /// <summary>
    /// Every public factory of <see cref="ProblemResults"/>, so a new one is driven without being listed, and the container's
    /// body for the statuses the framework resolves. A factory's parameters say which optional members it fills.
    /// </summary>
    private static IReadOnlyList<(string Name, ProblemResult Refusal, string[] Optional)> Writers()
    {
        var factories = typeof(ProblemResults)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.ReturnType == typeof(ProblemResult))
            .Select(factory => (
                Name: $"ProblemResults.{factory.Name}({string.Join(", ", factory.GetParameters().Select(parameter => parameter.Name))})",
                Refusal: (ProblemResult)factory.Invoke(null, factory.GetParameters().Select(ArgumentFor).ToArray())!,
                Optional: factory.GetParameters().SelectMany(MembersFilledBy).Distinct().ToArray()));
        var container = new[] { 400, 404, 405, 406, 415, 418, 500 }
            .Select(status => (Name: $"ContainerProblems.For({status})", Refusal: ContainerProblems.For(status), Optional: Array.Empty<string>()));
        return [.. factories, .. container];
    }

    private static object ArgumentFor(ParameterInfo parameter) => parameter.ParameterType switch
    {
        var type when type == typeof(string) => parameter.Name == "permission" ? "case:approve" : "A sentence.",
        var type when type == typeof(int?) => 3,
        var type when type == typeof(ProblemScope) => ProblemScope.PROJECT,
        var type when type == typeof(IReadOnlyDictionary<string, IReadOnlyList<string>>) =>
            new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["title"] = [FieldSentence] },
        _ => throw new InvalidOperationException($"No sample for {parameter.ParameterType.Name} {parameter.Name}."),
    };

    private static string[] MembersFilledBy(ParameterInfo parameter) => parameter.ParameterType switch
    {
        var type when type == typeof(int?) => ["errors", "line"],
        var type when type == typeof(ProblemScope) => ["permission", "scope"],
        var type when type == typeof(IReadOnlyDictionary<string, IReadOnlyList<string>>) => ["errors"],
        _ => [],
    };

    private static JsonElement Parse(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    private sealed record Refused(string Name, int Status, string? ContentType, JsonElement Body, IReadOnlyList<string> Optional)
    {
        public IReadOnlyList<string> Members { get; } = Body.EnumerateObject().Select(member => member.Name).ToList();
    }
}
