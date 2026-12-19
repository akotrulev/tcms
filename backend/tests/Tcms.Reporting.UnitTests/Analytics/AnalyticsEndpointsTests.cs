using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Http;
using Tcms.Reporting.Analytics;

namespace Tcms.Reporting.UnitTests.Analytics;

/// <summary>What a gated read answers, and the windows that are refused before anything is read.</summary>
[TestFixture]
public sealed class AnalyticsEndpointsTests
{
    [Test]
    public async Task Should_RefuseTheWindow_When_TheFlowDoesNotOfferIt()
    {
        await using var provider = ReportingServices.Build();
        await using var scope = provider.CreateAsyncScope();

        var answer = await AnalyticsEndpoints.FlowAsync(
            Guid.CreateVersion7(), "9", new DefaultHttpContext(), scope.ServiceProvider.GetRequiredService<FlowService>(), CancellationToken.None);

        var problem = ((ProblemResult)answer).Problem;
        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(400));
            Assert.That(problem.Errors?["weeks"], Is.EqualTo(new[] { "Must be one of [8, 12, 26]." }));
        });
    }

    [TestCase(null, true, 90)]
    [TestCase("", true, 90)]
    [TestCase("30", true, 30)]
    [TestCase("45", false, 45)]
    [TestCase("ninety", false, 0)]
    public void Should_FallBackOnlyWhenNoWindowIsAsked_When_ReadingTheParameter(string? asked, bool offered, int window)
    {
        var accepted = AnalyticsEndpoints.TryWindow(asked, 90, [30, 90, 180], out var read);

        Assert.Multiple(() =>
        {
            Assert.That(accepted, Is.EqualTo(offered));
            Assert.That(read, Is.EqualTo(window));
        });
    }

    [TestCase(nameof(ProjectScope.Gate.Unreachable), 404)]
    [TestCase(nameof(ProjectScope.Gate.Denied), 403)]
    [TestCase(nameof(ProjectScope.Gate.Allowed), 404)]
    public void Should_AnswerTheRefusal_When_ThereIsNoReport(string gate, int status)
    {
        var answer = AnalyticsEndpoints.Answer(new AnalyticsRead<string>(Enum.Parse<ProjectScope.Gate>(gate), null));

        Assert.That(((IStatusCodeHttpResult)answer).StatusCode, Is.EqualTo(status));
    }

    [Test]
    public void Should_AnswerTheReport_When_TheGateAllowedAndThereIsOne()
    {
        var answer = AnalyticsEndpoints.Answer(new AnalyticsRead<string>(ProjectScope.Gate.Allowed, "report"));

        Assert.That(((IValueHttpResult)answer).Value, Is.EqualTo("report"));
    }
}
