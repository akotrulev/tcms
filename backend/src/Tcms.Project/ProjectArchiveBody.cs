namespace Tcms.Project;

/// <summary><c>PUT /projects/{projectId}/archive</c>'s body: a nullable flag, so <c>{}</c> is a field error, not "set it to false".</summary>
public sealed record ProjectArchiveBody(bool? Archived);
