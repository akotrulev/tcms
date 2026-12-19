using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Tcms.Server.UnitTests.Seeding;

/// <summary>
/// The <c>Tcms.Operator</c> spans and refusals of the test that opens it, and no other's: both listeners keep only what is
/// emitted under this object's own parent activity.
/// </summary>
internal sealed class OperatorSignals : IDisposable
{
    private readonly Activity parent = new Activity("test").Start();
    private readonly List<Activity> spans = [];
    private readonly ActivityListener listener;
    private readonly MeterListener meters = new();

    public OperatorSignals()
    {
        listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Tcms.Operator",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = span =>
            {
                if (span.TraceId == parent.TraceId)
                {
                    spans.Add(span);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
        meters.InstrumentPublished = (instrument, subscriber) =>
        {
            if (instrument.Name == "tcms.operator.seed.refusals")
            {
                subscriber.EnableMeasurementEvents(instrument);
            }
        };
        meters.SetMeasurementEventCallback<long>((_, _, tags, _) =>
        {
            if (Activity.Current?.TraceId == parent.TraceId)
            {
                RefusedElements.Add(tags[0].Value as string);
            }
        });
        meters.Start();
    }

    public List<string?> RefusedElements { get; } = [];

    public object?[] ExitCodes(string span) =>
        [.. spans.Where(found => found.OperationName == span).Select(found => found.GetTagItem("process.exit.code"))];

    public void Dispose()
    {
        meters.Dispose();
        listener.Dispose();
        parent.Dispose();
    }
}
