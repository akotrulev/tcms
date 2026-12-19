using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>Each label route asks the service for its own act and answers it with that act's status and sentence.</summary>
[TestFixture]
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public sealed class LabelRouteTests
{
    private const string Configure = "You do not have permission to configure this project's labels.";

    private readonly ILabelService labels = Substitute.For<ILabelService>();
    private readonly DefaultHttpContext http = new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, Third.ToString())])),
    };

    private static TrackerGate<LabelOutcome> Denied() => new TrackerGate<LabelOutcome>.Denied();

    private static string? DetailOf(IResult result) => (result as ProblemResult)?.Problem.Detail;

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public async Task Should_NameTheConfigureSentence_When_AConfiguringRouteIsDenied()
    {
        var input = new LabelInput("label-1", "bug");
        labels.CreateAsync(Third, First, input, Arg.Any<CancellationToken>()).Returns(Denied());
        labels.UpdateAsync(Third, First, input, Arg.Any<CancellationToken>()).Returns(Denied());
        labels.DeleteAsync(Third, First, Arg.Any<CancellationToken>()).Returns(Denied());

        var answers = new[]
        {
            await LabelEndpoints.CreateAsync(First, input, http, labels, CancellationToken.None),
            await LabelEndpoints.UpdateAsync(First, input, http, labels, CancellationToken.None),
            await LabelEndpoints.DeleteAsync(First, http, labels, CancellationToken.None),
        };

        Assert.That(answers.Select(DetailOf), Is.All.EqualTo(Configure));
    }

    [Test]
    public async Task Should_NameTheEditSentence_When_PuttingLabelsOnAnIssueIsDenied()
    {
        var input = new IssueLabelsInput([]);
        labels.PutIssueLabelsAsync(Third, "ACME-1", input, Arg.Any<CancellationToken>()).Returns(Denied());

        var answer = await LabelEndpoints.PutIssueLabelsAsync("ACME-1", input, http, labels, CancellationToken.None);

        Assert.That(DetailOf(answer), Is.EqualTo("You do not have permission to edit issues in this project."));
    }

    [Test]
    public async Task Should_Answer404_When_TheListedProjectIsUnreachable()
    {
        labels.ListAsync(Third, First, Arg.Any<CancellationToken>()).Returns((IReadOnlyList<Label>?)null);

        var answer = await LabelEndpoints.ListAsync(First, http, labels, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }

    [Test]
    public async Task Should_Answer200_When_TheProjectsLabelsAreListed()
    {
        labels.ListAsync(Third, First, Arg.Any<CancellationToken>()).Returns([new Label("label-1", Second, "bug")]);

        var answer = await LabelEndpoints.ListAsync(First, http, labels, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(200));
    }
}
