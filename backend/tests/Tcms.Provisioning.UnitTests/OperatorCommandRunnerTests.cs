using Microsoft.Extensions.Logging.Abstractions;

namespace Tcms.Provisioning.UnitTests;

[TestFixture]
public sealed class OperatorCommandRunnerTests
{
    [Test]
    public async Task Should_PrintTheAnswerAndReturnItsCode_When_TheCommandAnswers()
    {
        var (exitCode, output) = await RunAsync((_, _) => Task.FromResult(new OperatorAnswer(3, ["one", "", "two"])));

        Assert.That((exitCode, output), Is.EqualTo((3, "one\n\ntwo\n")));
    }

    [Test]
    public async Task Should_PrintTheReasonAboveTheUsage_When_AnArgumentIsWrong()
    {
        var (exitCode, output) = await RunAsync((options, _) => Task.FromResult(new OperatorAnswer(0, [options.Required("slug")])));

        Assert.That((exitCode, output), Is.EqualTo((2, "Missing required argument --slug\n\nUsage: fake\n")));
    }

    [Test]
    public async Task Should_ExitOneWithoutQuotingTheCause_When_TheCommandFails()
    {
        var (exitCode, output) = await RunAsync((_, _) => throw new InvalidOperationException("the cause"));

        Assert.Multiple(() =>
        {
            Assert.That(exitCode, Is.EqualTo(1));
            Assert.That(output, Does.StartWith("fake failed and nothing was changed."));
            Assert.That(output, Does.Not.Contain("the cause"), "the cause belongs to the log, with its stack");
        });
    }

    [Test]
    public async Task Should_LetTheCancellationThrough_When_TheRunIsCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Assert.ThrowsAsync<OperationCanceledException>(() => RunAsync(
            (_, token) => Task.FromException<OperatorAnswer>(new OperationCanceledException(token)), cancelled.Token));
    }

    private static async Task<(int ExitCode, string Output)> RunAsync(
        Func<OperatorOptions, CancellationToken, Task<OperatorAnswer>> work, CancellationToken cancellationToken = default)
    {
        var runner = new OperatorCommandRunner([new FakeCommand(work)], NullLogger<OperatorCommandRunner>.Instance);
        await using var output = new StringWriter { NewLine = "\n" };
        var exitCode = await runner.RunAsync("fake", [], output, cancellationToken);
        return (exitCode, output.ToString());
    }

    private sealed class FakeCommand(Func<OperatorOptions, CancellationToken, Task<OperatorAnswer>> work) : IOperatorCommand
    {
        public string Name => "fake";

        public string SpanName => "provisioning.fake";

        public string Usage => "Usage: fake";

        public Task<OperatorAnswer> RunAsync(OperatorOptions options, CancellationToken cancellationToken) => work(options, cancellationToken);
    }
}
