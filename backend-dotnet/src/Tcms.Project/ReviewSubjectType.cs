namespace Tcms.Project;

/// <summary>
/// What a review is about — the Java <c>ReviewSubjectType</c>. Each member is answered for by one
/// <see cref="IReviewSubjectDirectory"/> in the module that owns its table: a case and a suite by the repository
/// (plan 027), a plan by execution (028), a documentation page by documentation (029).
/// </summary>
public enum ReviewSubjectType
{
    Case,
    Suite,
    Plan,
    Doc,
}
