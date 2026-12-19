using Tcms.Tracker;

namespace Tcms.IntegrationTests.Harness;

/// <summary>Opens what a tracker service answered, asserting which arm it is (plan 030 Q2): the Java tests' <c>isInstanceOf</c>.</summary>
public static class TrackerAnswers
{
    /// <summary>The value of an <c>Allowed</c> gate; any other arm fails the test.</summary>
    public static T Allowed<T>(TrackerGate<T> gate)
    {
        Assert.That(gate, Is.TypeOf<TrackerGate<T>.Allowed>(), $"the gate over {typeof(T).Name}");
        return ((TrackerGate<T>.Allowed)gate).Value;
    }

    /// <summary>The outcome of an <c>Allowed</c> gate as its arm <typeparamref name="TArm"/>.</summary>
    public static TArm Arm<TArm, TOutcome>(TrackerGate<TOutcome> gate)
        where TArm : class, TOutcome
        where TOutcome : class
    {
        var outcome = Allowed(gate);
        Assert.That(outcome, Is.TypeOf<TArm>(), $"the {typeof(TOutcome).Name}: {outcome}");
        return (TArm)outcome;
    }
}
