namespace Tcms.Tracker;

/// <summary>
/// What a gated tracker call answered — the Java <c>GateResult</c> over <typeparamref name="T"/>. <see cref="Unreachable"/> is the
/// bodiless 404 (absent, another company's, or not visible to the caller, alike); <see cref="Denied"/> the 403 of a caller who can see
/// the project.
/// </summary>
public abstract record TrackerGate<T>
{
    private TrackerGate()
    {
    }

    public sealed record Allowed(T Value) : TrackerGate<T>;

    public sealed record Denied : TrackerGate<T>;

    public sealed record Unreachable : TrackerGate<T>;
}
