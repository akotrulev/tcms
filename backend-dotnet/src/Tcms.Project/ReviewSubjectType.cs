using System.Text.Json.Serialization;

namespace Tcms.Project;

/// <summary>
/// What a review is about — the Java <c>ReviewSubjectType</c>. Each member is answered for by one
/// <see cref="IReviewSubjectDirectory"/> in the module that owns its table: a case and a suite by the repository
/// (plan 027), a plan by execution (028), a documentation page by documentation (029).
/// </summary>
/// <remarks>
/// The member names are the Java enum's (<c>CASE</c>), as <c>review.subject_type</c> stores them and as an outbox payload
/// carries them: a consumer indexes its subject directories on that spelling (plan 026 B8).
/// </remarks>
public enum ReviewSubjectType
{
    [JsonStringEnumMemberName("CASE")]
    Case,

    [JsonStringEnumMemberName("SUITE")]
    Suite,

    [JsonStringEnumMemberName("PLAN")]
    Plan,

    [JsonStringEnumMemberName("DOC")]
    Doc,
}
