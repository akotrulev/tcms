using System.Diagnostics;

namespace Tcms.Integration.Tracker;

/// <summary>The span and the counter of one exchange with a tracker, shared by the real client and the fake.</summary>
internal static class TrackerCallTrace
{
    public const string Fake = "fake";

    public const string Ok = "ok";

    public const string Unavailable = "unavailable";

    public const string Refused = "refused";

    public static Activity? Start(string provider, string operation) =>
        IntegrationTelemetry.Source.StartActivity(IntegrationTelemetry.TrackerCallSpan, ActivityKind.Internal)
            ?.SetTag(IntegrationTelemetry.ProviderTag, provider)
            .SetTag(IntegrationTelemetry.OperationTag, operation);

    public static void End(Activity? span, string provider, string outcome)
    {
        if (outcome != Ok)
        {
            span?.SetStatus(ActivityStatusCode.Error, outcome);
        }

        IntegrationTelemetry.TrackerCalls.Add(
            1,
            new KeyValuePair<string, object?>(IntegrationTelemetry.ProviderTag, provider),
            new KeyValuePair<string, object?>(IntegrationTelemetry.OutcomeTag, outcome));
    }
}
