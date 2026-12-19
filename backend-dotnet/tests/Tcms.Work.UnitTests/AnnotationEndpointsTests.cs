using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;

namespace Tcms.Work.UnitTests;

/// <summary>The two refusals <c>PUT /board/annotations/…</c> answers before it writes anything.</summary>
[TestFixture]
public sealed class AnnotationEndpointsTests
{
    private const string SourceId = "11111111-1111-4111-8111-111111111111";

    private static async Task<IResult> PutAsync(string sourceId, string body)
    {
        await using var provider = WorkServices.Build();
        await using var scope = provider.CreateAsyncScope();
        using var document = JsonDocument.Parse(body);
        return await AnnotationEndpoints.PutAsync(
            "ISSUE", sourceId, document.RootElement, new DefaultHttpContext(),
            scope.ServiceProvider.GetRequiredService<AnnotationService>(), CancellationToken.None);
    }

    [TestCase("not-a-uuid")]
    [TestCase("11111111111141118111111111111111")]
    public async Task Should_Answer404_When_TheSourceIdIsNotAUuid(string sourceId) =>
        Assert.That(((IStatusCodeHttpResult)await PutAsync(sourceId, "{}")).StatusCode, Is.EqualTo(404));

    [TestCase("[]")]
    [TestCase("""{"personalDueDate":"2026-03-10T09:00:00Z"}""")]
    [TestCase("""{"flagged":"yes"}""")]
    public async Task Should_Answer400NamingTheBody_When_ItCannotBeRead(string body)
    {
        var refusal = (ProblemResult)await PutAsync(SourceId, body);

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Problem.Status, Is.EqualTo(400));
            Assert.That(refusal.Problem.Errors?.Keys, Is.EqualTo(new[] { "body" }));
        });
    }
}
