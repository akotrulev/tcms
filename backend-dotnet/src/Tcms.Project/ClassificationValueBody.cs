namespace Tcms.Project;

/// <summary>
/// The classification value writes' body, read with a nullable <c>dimensionId</c>: the contract's
/// <c>ClassificationValueInput</c> would bind a missing one as the empty id, and an edit may leave it out.
/// </summary>
internal sealed record ClassificationValueBody(Guid? DimensionId, string? Name, Guid? ParentId, string? Color);
