namespace Tcms.Tracker.Imports;

/// <summary>One comment on a source issue; an unmatched <paramref name="AuthorName"/> is kept as text.</summary>
public sealed record SourceComment(string AuthorName, string? AuthorEmail, string Body, DateTimeOffset CreatedAt);
