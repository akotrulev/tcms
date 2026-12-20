namespace Tcms.Tracker.Imports;

/// <summary>
/// One comment on a source issue; an unmatched <paramref name="AuthorName"/> is kept as text.
/// <paramref name="CreatedAt"/> is null when the source's date cannot be read.
/// </summary>
public sealed record SourceComment(string AuthorName, string? AuthorEmail, string Body, DateTimeOffset? CreatedAt);
