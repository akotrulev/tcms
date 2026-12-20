namespace Tcms.Tracker.Imports;

/// <summary>Somebody who appears in the source project; <paramref name="Email"/> is null when the source will not disclose it.</summary>
public sealed record SourcePerson(string SourceName, string? Email);
