using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tcms.Execution.Runs;
using Tcms.Http;

namespace Tcms.Execution.UnitTests.Runs;

/// <summary>What a run write answers before it needs a database, and how each refusal is mapped.</summary>
[TestFixture]
public sealed class RunWriteTests
{
    private static readonly Guid Project = new("00000000-0000-0000-0000-0000000000b0");

    [Test]
    public async Task Should_LetTheWriteRun_When_NoKeyIsSent()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var creates = scope.ServiceProvider.GetRequiredService<RunCreateService>();

        Assert.That(await creates.ReplayOfAsync(Project, null, TestContext.CurrentContext.CancellationToken), Is.Null);
    }

    [Test]
    public async Task Should_RefuseTheHeader_When_TheKeyIsTooLong()
    {
        await using var provider = ExecutionServices.Build();
        await using var scope = provider.CreateAsyncScope();
        var creates = scope.ServiceProvider.GetRequiredService<RunCreateService>();

        var outcome = await creates.ReplayOfAsync(Project, new string('k', 201), TestContext.CurrentContext.CancellationToken);

        Assert.That(
            (outcome as RunWrite.Invalid)?.Errors["Idempotency-Key"],
            Is.EqualTo(new[] { "Send a key of at most 200 characters." }));
    }

    [TestCase("notfound", 404)]
    [TestCase("forbidden", 403)]
    [TestCase("invalid", 400)]
    [TestCase("gated", 409)]
    [TestCase("refused", 409)]
    public void Should_AnswerTheStatus_When_AWriteIsRefused(string kind, int status)
    {
        var refused = RunEndpoints.Refusal(Outcome(kind), "create runs in this project");

        Assert.That(((IStatusCodeHttpResult)refused).StatusCode, Is.EqualTo(status));
    }

    [TestCase("forbidden", "Not allowed", "You do not have permission to create runs in this project.")]
    [TestCase("gated", "This run needs approved cases", "why")]
    [TestCase("refused", "This run cannot change that way", "why")]
    public void Should_WordTheProblemAsTheJavaDid_When_AWriteIsRefused(string kind, string title, string detail)
    {
        var problem = ((ProblemResult)RunEndpoints.Refusal(Outcome(kind), "create runs in this project")).Problem;

        Assert.That((problem.Title, problem.Detail), Is.EqualTo((title, detail)));
    }

    [Test]
    public void Should_Throw_When_ASuccessIsMappedAsARefusal() =>
        Assert.That(() => RunEndpoints.Refusal(new RunWrite.Created(null!), "x"), Throws.InvalidOperationException);

    private static RunWrite Outcome(string kind) => kind switch
    {
        "notfound" => new RunWrite.NotFound(),
        "forbidden" => new RunWrite.Forbidden(),
        "invalid" => new RunWrite.Invalid(new Dictionary<string, IReadOnlyList<string>>()),
        "gated" => new RunWrite.Gated("why"),
        _ => new RunWrite.Refused("why"),
    };
}
