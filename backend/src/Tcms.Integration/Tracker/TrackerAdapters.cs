using Tcms.Http.Contract;

namespace Tcms.Integration.Tracker;

/// <summary>The adapter for a provider.</summary>
internal sealed class TrackerAdapters(IEnumerable<ITrackerPort> adapters)
{
    public ITrackerPort For(TrackerProvider provider) =>
        adapters.FirstOrDefault(adapter => adapter.Supports(provider))
        ?? throw new TrackerUnavailableException($"This instance has no adapter for {provider}.");
}
