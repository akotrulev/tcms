namespace Tcms.Tracker.Imports;

/// <summary>
/// What one write pass produced — the Java <c>ImportCounts</c>. Named members, because five adjacent integers transpose
/// without a compile error.
/// </summary>
/// <param name="DroppedValues">How many values were lost, not how many fields.</param>
internal sealed record ImportCounts(int Issues, int Releases, int Comments, int Labels, int DroppedValues);
