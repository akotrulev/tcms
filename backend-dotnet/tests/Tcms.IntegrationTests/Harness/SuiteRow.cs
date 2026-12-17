namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// A suite row as the suite tests seed it (plan 027 Q1): the display key and its sequence number, the name, the
/// lifecycle status it stands in, its sibling position and whether it is soft-deleted — the columns the Java fixtures wrote
/// by SQL.
/// </summary>
public sealed record SuiteRow(string Key, long KeySeq, string Name, string Status, int Position = 0, bool Deleted = false);
