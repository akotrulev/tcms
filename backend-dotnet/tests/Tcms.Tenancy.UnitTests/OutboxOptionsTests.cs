namespace Tcms.Tenancy.UnitTests;

[TestFixture]
public sealed class OutboxOptionsTests
{
    private static OutboxOptions Ladder(params TimeSpan[] rungs)
    {
        var options = new OutboxOptions();
        foreach (var rung in rungs)
        {
            options.Backoff.Add(rung);
        }

        return options;
    }

    [TestCase(0, 1)]
    [TestCase(-3, 1)]
    [TestCase(1, 1)]
    [TestCase(2, 5)]
    [TestCase(3, 15)]
    [TestCase(100, 15)]
    public void Should_ClampToTheLadder_When_TheAttemptIsOutsideIt(int attempt, int minutes)
    {
        var options = Ladder(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

        Assert.That(options.BackoffAfter(attempt), Is.EqualTo(TimeSpan.FromMinutes(minutes)));
    }

    [Test]
    public void Should_UseTheDefaultLadder_When_NoRungIsConfigured()
    {
        var options = new OutboxOptions();

        Assert.That(
            Enumerable.Range(1, 6).Select(options.BackoffAfter),
            Is.EqualTo(OutboxOptions.DefaultBackoff.Append(TimeSpan.FromHours(6))));
    }

    [Test]
    public void Should_HaveNoFailures_When_TheDefaultsAreUsed()
    {
        Assert.That(OutboxOptionsValidator.Failures(new OutboxOptions()), Is.Empty);
    }

    [Test]
    public void Should_ListEveryFailure_When_SeveralOptionsAreWrong()
    {
        var options = Ladder(TimeSpan.FromSeconds(-1));
        options.Interval = TimeSpan.FromMinutes(-1);
        options.BatchSize = 0;
        options.MaxAttempts = 0;
        options.Lease = TimeSpan.FromMinutes(-2);

        var failures = OutboxOptionsValidator.Failures(options);

        Assert.Multiple(() =>
        {
            Assert.That(failures, Has.Count.EqualTo(5));
            Assert.That(failures, Has.Some.Contains("Tcms:Outbox:Interval"));
            Assert.That(failures, Has.Some.Contains("Tcms:Outbox:BatchSize"));
            Assert.That(failures, Has.Some.Contains("Tcms:Outbox:MaxAttempts"));
            Assert.That(failures, Has.Some.Contains("delivered twice"));
            Assert.That(failures, Has.Some.Contains("Tcms:Outbox:Backoff"));
        });
    }

    [Test]
    public void Should_ReturnSuccess_When_ValidatingGoodOptions()
    {
        var result = new OutboxOptionsValidator().Validate(name: null, new OutboxOptions());

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public void Should_ReturnTheFailures_When_ValidatingBadOptions()
    {
        var result = new OutboxOptionsValidator().Validate(name: null, new OutboxOptions { BatchSize = 0 });

        Assert.That(result.Failures, Has.Some.Contains("BatchSize"));
    }
}
