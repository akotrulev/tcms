namespace Tcms.Project;

/// <summary><c>PUT /projects/{projectId}/color</c>'s body: a string, so a colour outside the eight is a field error, not a framework 400.</summary>
internal sealed record ProjectColorBody(string? Color);
