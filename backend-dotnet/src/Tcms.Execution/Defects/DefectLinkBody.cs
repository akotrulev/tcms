namespace Tcms.Execution.Defects;

/// <summary>
/// The <c>DefectLinkInput</c> body with every member nullable, so an absent one is a field error. It has no provider and no
/// status: a caller names a binding, and the server says which tracker that is.
/// </summary>
internal sealed record DefectLinkBody(Guid? BindingId, string? ExternalKey, string? Url);
