using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Tcms.Execution.Schedules;
using Tcms.Execution.UnitTests.Runs;
using Tcms.Http;

namespace Tcms.Execution.UnitTests.Schedules;

[TestFixture]
public sealed class RunScheduleWriteTests
{
    [Test]
    public void Should_LetTheCallerThrough_When_TheGateAllows() =>
        Assert.That(RunScheduleWrite.RefusedBy(ProjectScope.Gate.Allowed), Is.Null);

    [Test]
    public void Should_Forbid_When_TheGateDenies() =>
        Assert.That(RunScheduleWrite.RefusedBy(ProjectScope.Gate.Denied), Is.TypeOf<RunScheduleWrite.Forbidden>());

    [Test]
    public void Should_AnswerNotFound_When_TheProjectIsUnreachable() =>
        Assert.That(RunScheduleWrite.RefusedBy(ProjectScope.Gate.Unreachable), Is.TypeOf<RunScheduleWrite.NotFound>());

    [Test]
    public async Task Should_AnswerStale_When_TheWriteLosesTheRace()
    {
        var outcome = await RunScheduleWrite.OrStaleAsync(() => throw new DbUpdateConcurrencyException());

        Assert.That(outcome, Is.TypeOf<RunScheduleWrite.Stale>());
    }

    [Test]
    public void Should_Answer409NamingTheReload_When_TheWriteIsStale()
    {
        var problem = (ProblemResult)RunScheduleEndpoints.Answer(TestIds.Of(1), new RunScheduleWrite.Stale());

        Assert.Multiple(() =>
        {
            Assert.That(problem.Problem.Status, Is.EqualTo(409));
            Assert.That(problem.Problem.Title, Is.EqualTo("Somebody else saved first"));
        });
    }

    [Test]
    public void Should_Answer403NamingNoKey_When_TheWriteIsForbidden()
    {
        var problem = (ProblemResult)RunScheduleEndpoints.Answer(TestIds.Of(1), new RunScheduleWrite.Forbidden());

        Assert.Multiple(() =>
        {
            Assert.That(problem.Problem.Status, Is.EqualTo(403));
            Assert.That(problem.Problem.Detail, Does.Not.Contain("result:submit"));
        });
    }

    [TestCase(typeof(RunScheduleWrite.Deleted), 204)]
    [TestCase(typeof(RunScheduleWrite.NotFound), 404)]
    public void Should_AnswerBodiless(Type outcome, int status)
    {
        var result = RunScheduleEndpoints.Answer(TestIds.Of(1), (RunScheduleWrite)Activator.CreateInstance(outcome, nonPublic: true)!);

        Assert.That(((IStatusCodeHttpResult)result).StatusCode, Is.EqualTo(status));
    }
}
