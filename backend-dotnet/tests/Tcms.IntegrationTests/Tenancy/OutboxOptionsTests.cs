using Tcms.IntegrationTests.Harness;

namespace Tcms.IntegrationTests.Tenancy;

/// <summary>
/// The outbox options refuse the combinations that are silently wrong, and the backoff ladder saturates rather
/// than running off its end.
/// Ported from <c>backend/src/test/java/com/tcms/tenancy/OutboxPropertiesTest.java</c>.
/// </summary>
/// <remarks>
/// Red until B5 binds <see cref="OutboxBinding.Validate"/> and <see cref="OutboxBinding.BackoffAfter"/> to its
/// <c>OutboxOptions</c> (plan 025 D32). A refusal is a validation failure naming the option, in its .NET
/// spelling (<c>Interval</c>, <c>BatchSize</c>, <c>MaxAttempts</c>) where the Java named the property key.
/// </remarks>
[TestFixture]
[Category("DotnetOnly")]
public sealed class OutboxOptionsTests : DotnetOnlyTest
{
    private static readonly IReadOnlyList<TimeSpan> OneMinute = [TimeSpan.FromMinutes(1)];

    [Test]
    public void Should_Refuse_When_TheLeaseIsShorterThanTheInterval()
    {
        var failures = OutboxBinding.Validate(new OutboxSettings(true, TimeSpan.FromMinutes(1), 100, TimeSpan.FromSeconds(30), 8, OneMinute));

        Assert.That(failures, Has.Some.Contains("delivered twice"),
            "a row due again while its first attempt runs is claimed by the next tick and handled twice");
    }

    [Test]
    public void Should_Accept_When_TheLeaseEqualsTheInterval()
    {
        var failures = OutboxBinding.Validate(new OutboxSettings(true, TimeSpan.FromMinutes(1), 100, TimeSpan.FromMinutes(1), 8, OneMinute));

        Assert.That(failures, Is.Empty, "the boundary is inclusive");
    }

    [Test]
    public void Should_Refuse_When_TheIntervalIsNotPositive()
    {
        var failures = OutboxBinding.Validate(new OutboxSettings(true, TimeSpan.Zero, 100, TimeSpan.FromMinutes(5), 8, OneMinute));

        Assert.That(failures, Has.Some.Contains("Interval"));
    }

    [Test]
    public void Should_Refuse_When_TheBatchSizeIsBelowOne()
    {
        var failures = OutboxBinding.Validate(new OutboxSettings(true, TimeSpan.FromMinutes(1), 0, TimeSpan.FromMinutes(5), 8, OneMinute));

        Assert.That(failures, Has.Some.Contains("BatchSize"), "a loop that never delivers");
    }

    [Test]
    public void Should_Refuse_When_TheAttemptCeilingIsBelowOne()
    {
        var failures = OutboxBinding.Validate(new OutboxSettings(true, TimeSpan.FromMinutes(1), 100, TimeSpan.FromMinutes(5), 0, OneMinute));

        Assert.That(failures, Has.Some.Contains("MaxAttempts"), "nothing would ever be delivered once");
    }

    [TestCase(1, 1)]
    [TestCase(2, 5)]
    [TestCase(3, 5)]
    [TestCase(99, 5)]
    public void Should_RepeatTheLastRung_When_TheAttemptIsBeyondTheLadder(int attempt, int expectedMinutes)
    {
        var settings = new OutboxSettings(
            true, TimeSpan.FromMinutes(1), 100, TimeSpan.FromMinutes(5), 8, [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)]);

        var backoff = OutboxBinding.BackoffAfter(settings, attempt);

        Assert.That(backoff, Is.EqualTo(TimeSpan.FromMinutes(expectedMinutes)),
            $"attempt {attempt}: an index past the list would throw inside the failure path, the one that must survive");
    }
}
