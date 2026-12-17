namespace Tcms.Project;

/// <summary>A review comment's body, every member nullable: a missing body is a field error, not a framework 400.</summary>
internal sealed record ReviewCommentBody(string? Body, Guid? ParentId);
