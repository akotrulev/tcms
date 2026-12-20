namespace Tcms.Repository.Lifecycle;

/// <summary>
/// <c>POST …/clone</c>. A title is required and never invented (a default ships two rows a reader cannot tell apart, and the dialog is where a
/// suggestion belongs), so it is nullable here and refused by the create path's own validation. A null suite is the source's own.
/// </summary>
internal sealed record CloneBody(string? Title, Guid? SuiteId);
