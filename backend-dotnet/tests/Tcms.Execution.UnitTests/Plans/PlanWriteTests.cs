using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution.Plans;
using Tcms.Http;
using Tcms.Tenancy;

namespace Tcms.Execution.UnitTests.Plans;

/// <summary>What a plan write answers before it needs a database, and how each outcome is mapped.</summary>
[TestFixture]
public sealed class PlanWriteTests
{
    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000b0");

    [Test]
    public async Task Should_LetTheWriteRun_When_NoKeyIsSent()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var creates = scope.ServiceProvider.GetRequiredService<PlanCreateService>();

        Assert.That(await creates.ReplayOfAsync(Project, null, TestContext.CurrentContext.CancellationToken), Is.Null);
    }

    [Test]
    public async Task Should_RefuseTheHeader_When_TheKeyIsTooLong()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var creates = scope.ServiceProvider.GetRequiredService<PlanCreateService>();

        var outcome = await creates.ReplayOfAsync(Project, new string('k', 201), TestContext.CurrentContext.CancellationToken);

        Assert.That(outcome, Is.InstanceOf<PlanWrite.Invalid>());
        Assert.That(((PlanWrite.Invalid)outcome!).Errors["Idempotency-Key"], Is.EqualTo(new[] { "Send a key of at most 200 characters." }));
    }

    [Test]
    public void Should_Answer404Bodiless403And400_When_AWriteIsRefused()
    {
        var notFound = PlanEndpoints.Refusal(new PlanWrite.NotFound(), "create test plans in this project");
        var forbidden = PlanEndpoints.Refusal(new PlanWrite.Forbidden(), "create test plans in this project");
        var invalid = PlanEndpoints.Refusal(new PlanWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>()), "x");

        Assert.Multiple(() =>
        {
            Assert.That(((Microsoft.AspNetCore.Http.IStatusCodeHttpResult)notFound).StatusCode, Is.EqualTo(404));
            Assert.That(((Microsoft.AspNetCore.Http.IStatusCodeHttpResult)forbidden).StatusCode, Is.EqualTo(403));
            Assert.That(((ProblemResult)forbidden).Problem.Detail, Is.EqualTo("You do not have permission to create test plans in this project."));
            Assert.That(((Microsoft.AspNetCore.Http.IStatusCodeHttpResult)invalid).StatusCode, Is.EqualTo(400));
        });
    }

    [Test]
    public void Should_Throw_When_ASuccessIsMappedAsARefusal() =>
        Assert.That(() => PlanEndpoints.Refusal(new PlanWrite.Created(null!), "x"), Throws.InvalidOperationException);

    [TestCase("stale", "Reload the plan to see the newer version, then reapply your change.")]
    [TestCase("refused", "Only a draft plan can be submitted for review.")]
    public void Should_Answer409_When_TheWriteIsStaleOrThePlanRefuses(string kind, string detail)
    {
        var outcomes = new Dictionary<string, PlanWrite>
        {
            ["stale"] = new PlanWrite.Stale(),
            ["refused"] = new PlanWrite.Refused("Only a draft plan can be submitted for review."),
        };

        var problem = ((ProblemResult)PlanEndpoints.Refusal(outcomes[kind], "x")).Problem;

        Assert.Multiple(() =>
        {
            Assert.That(problem.Status, Is.EqualTo(409));
            Assert.That(problem.Detail, Is.EqualTo(detail));
        });
    }

    [Test]
    public void Should_RefuseAsTheGateDid_When_TheProjectGateAnswers() =>
        Assert.Multiple(() =>
        {
            Assert.That(PlanWrite.RefusedBy(ProjectScope.Gate.Allowed), Is.Null);
            Assert.That(PlanWrite.RefusedBy(ProjectScope.Gate.Denied), Is.InstanceOf<PlanWrite.Forbidden>());
            Assert.That(PlanWrite.RefusedBy(ProjectScope.Gate.Unreachable), Is.InstanceOf<PlanWrite.NotFound>());
        });

    [Test]
    public async Task Should_AnswerStale_When_TheWriteLosesTheRace()
    {
        var outcome = await PlanWrite.OrStaleAsync(() => Task.FromException<PlanWrite>(new DbUpdateConcurrencyException()));

        Assert.That(outcome, Is.InstanceOf<PlanWrite.Stale>());
    }

    [Test]
    public void Should_LetAnyOtherFailureThrough_When_TheWriteFails() =>
        Assert.ThrowsAsync<DbUpdateException>(() => PlanWrite.OrStaleAsync(() => Task.FromException<PlanWrite>(new DbUpdateException())));

    [TestCase(1, "1 test run has been executed against this plan, so deleting it would leave that run pointing at a plan nobody can open. "
        + "Delete that run first if this plan really was never used.")]
    [TestCase(2, "2 test runs have been executed against this plan, so deleting it would leave those runs pointing at a plan nobody can open. "
        + "Delete those runs first if this plan really was never used.")]
    public void Should_CountTheRunsInTheWay_When_ADeleteIsRefused(int runs, string sentence) =>
        Assert.That(PlanDeleteService.RunsInTheWay(runs), Is.EqualTo(sentence));
}
