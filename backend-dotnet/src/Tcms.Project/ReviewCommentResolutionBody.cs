namespace Tcms.Project;

/// <summary>
/// A thread resolution's body. Nullable, as the Java's <c>Boolean</c> was: the contract's <c>bool</c> would read <c>{}</c>
/// as "re-open", where the Java answers a field error.
/// </summary>
internal sealed record ReviewCommentResolutionBody(bool? Resolved);
