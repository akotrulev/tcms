using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Tracker.Boards;
using static Tcms.Tracker.UnitTests.Workflow.WorkflowFixtures;

namespace Tcms.Tracker.UnitTests.Boards;

/// <summary>A project the caller cannot see is a bodiless 404 on both of its board reads.</summary>
[TestFixture]
public sealed class BoardRouteTests
{
    private static readonly DefaultHttpContext Caller = new()
    {
        User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TcmsClaims.Subject, Third.ToString())])),
    };

    private static int? StatusOf(IResult result) => ((IStatusCodeHttpResult)result).StatusCode;

    [Test]
    public async Task Should_Answer404_When_TheListedProjectIsUnreachable()
    {
        var boards = Substitute.For<IBoardConfigService>();
        boards.ListAsync(Third, First, Arg.Any<CancellationToken>()).Returns((IReadOnlyList<BoardSummary>?)null);

        var answer = await BoardConfigEndpoints.ListAsync(First, Caller, boards, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }

    [Test]
    public async Task Should_Answer404_When_TheCoveredProjectIsUnreachable()
    {
        var coverage = Substitute.For<IBoardCoverageService>();
        coverage.CoverageOfAsync(Third, First, Arg.Any<CancellationToken>()).Returns((BoardCoverage?)null);

        var answer = await BoardConfigEndpoints.CoverageAsync(First, Caller, coverage, CancellationToken.None);

        Assert.That(StatusOf(answer), Is.EqualTo(404));
    }
}
