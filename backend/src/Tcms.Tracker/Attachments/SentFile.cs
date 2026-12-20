namespace Tcms.Tracker.Attachments;

/// <summary>What a send to an upload link carries, none of it read yet.</summary>
/// <param name="EncodedName">The <c>X-Filename</c> header: percent-encoded UTF-8.</param>
/// <param name="DeclaredLength">The <c>Content-Length</c>; null for a chunked body.</param>
internal sealed record SentFile(string? EncodedName, string? ContentType, long? DeclaredLength, Stream Content);
