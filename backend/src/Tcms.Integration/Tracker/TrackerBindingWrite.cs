using View = Tcms.Http.Contract.TrackerBinding;

namespace Tcms.Integration.Tracker;

/// <summary>What a binding write answered — the Java <c>TrackerBindingService.Outcome</c>.</summary>
internal abstract record TrackerBindingWrite
{
    private TrackerBindingWrite()
    {
    }

    internal sealed record NotFound : TrackerBindingWrite;

    internal sealed record Forbidden : TrackerBindingWrite;

    internal sealed record Invalid(IReadOnlyDictionary<string, IReadOnlyList<string>> Errors) : TrackerBindingWrite;

    internal sealed record Stale : TrackerBindingWrite;

    internal sealed record Duplicate : TrackerBindingWrite;

    internal sealed record Saved(View View, bool Created) : TrackerBindingWrite;

    internal sealed record Deleted : TrackerBindingWrite;
}
