namespace Tcms.Documentation.Links;

/// <summary>
/// <c>BlockLinkInput</c> as it is read: every member nullable and every enum a string, so an absent source or a mistyped
/// relationship is a named field error and not a failure to read the body.
/// </summary>
internal sealed record BlockLinkBody(string? SourceType, Guid? SourceId, string? Relationship);

/// <summary><c>LinkRelabelInput</c> as it is read; see <see cref="BlockLinkBody"/>.</summary>
internal sealed record LinkRelabelBody(string? Relationship);

/// <summary><c>ExternalLinkInput</c> as it is read; see <see cref="BlockLinkBody"/>.</summary>
internal sealed record ExternalLinkBody(
    string? TargetKind,
    string? Relationship,
    string? Repo,
    string? Path,
    int? LineStart,
    int? LineEnd,
    string? CommitSha,
    string? Url);

/// <summary><c>IssueLinkInput</c> as it is read; see <see cref="BlockLinkBody"/>.</summary>
internal sealed record IssueLinkBody(Guid? BindingId, string? IssueId, string? Url);
