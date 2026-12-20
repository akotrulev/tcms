namespace Tcms.Execution.Runs;

/// <summary>What the approval gate's answer means — the Java <c>ApprovalGating</c>.</summary>
internal static class ApprovalGating
{
    /// <param name="Refusal">Why the run is refused; null means proceed.</param>
    /// <param name="Overridden">The gate fired and was overridden — not merely that the caller sent the flag.</param>
    internal sealed record Verdict(string? Refusal, bool Overridden)
    {
        public static Verdict Proceed { get; } = new(null, false);

        public static Verdict Fired(bool mayOverride, string refusal) =>
            mayOverride ? new Verdict(null, true) : new Verdict(refusal, false);
    }
}
