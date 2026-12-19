using Contract = Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// What each <see cref="ReviewSubjectType"/> stands for — its column value, its review key and its noun. The Java enum carried
/// these as members; a C# enum cannot.
/// </summary>
public static class ReviewSubjectTypes
{
    /// <summary>
    /// The one key a review comment costs, whatever the subject: the catalogue has one comment key where it has three review
    /// keys, because commenting is a tier, not a per-artifact judgement.
    /// </summary>
    public const string CommentPermission = "case:comment";

    /// <summary>The value <c>review.subject_type</c> stores.</summary>
    public static string ColumnOf(ReviewSubjectType subjectType) => subjectType switch
    {
        ReviewSubjectType.Case => "CASE",
        ReviewSubjectType.Suite => "SUITE",
        ReviewSubjectType.Plan => "PLAN",
        ReviewSubjectType.Doc => "DOC",
        _ => throw new ArgumentOutOfRangeException(nameof(subjectType), subjectType, "Not a review subject type."),
    };

    /// <summary>The project-scope key a peer verdict, a resolution or an assignment on this subject costs.</summary>
    public static string ReviewPermissionOf(ReviewSubjectType subjectType) => subjectType switch
    {
        ReviewSubjectType.Case => "case:review",
        ReviewSubjectType.Suite => "suite:review",
        ReviewSubjectType.Plan => "plan:review",
        ReviewSubjectType.Doc => "doc:review",
        _ => throw new ArgumentOutOfRangeException(nameof(subjectType), subjectType, "Not a review subject type."),
    };

    /// <summary>The subject in a sentence: <c>case</c>, <c>plan</c>.</summary>
    public static string NounOf(ReviewSubjectType subjectType) =>
        ColumnOf(subjectType).ToLowerInvariant();

    /// <summary>A stored column value back to its member.</summary>
    /// <exception cref="InvalidOperationException">The column holds a value no member names: the row and the code have
    /// drifted, which must fail loudly.</exception>
    public static ReviewSubjectType FromColumn(string column) => column switch
    {
        "CASE" => ReviewSubjectType.Case,
        "SUITE" => ReviewSubjectType.Suite,
        "PLAN" => ReviewSubjectType.Plan,
        "DOC" => ReviewSubjectType.Doc,
        _ => throw new InvalidOperationException($"'{column}' is not a review subject type."),
    };

    /// <summary>
    /// A request's subject type, trimmed and without case (the Java <c>valueOf(trim().toUpperCase())</c>); false for blank
    /// and for anything that is not a subject type.
    /// </summary>
    public static bool TryParse(string? value, out ReviewSubjectType subjectType)
    {
        subjectType = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var wanted = value.Trim();
        foreach (var candidate in Enum.GetValues<ReviewSubjectType>())
        {
            if (string.Equals(ColumnOf(candidate), wanted, StringComparison.OrdinalIgnoreCase))
            {
                subjectType = candidate;
                return true;
            }
        }

        return false;
    }

    /// <summary>The contract's enum for the same member.</summary>
    public static Contract.ReviewSubjectType ToContract(ReviewSubjectType subjectType) =>
        Http.ContractEnum.Parse<Contract.ReviewSubjectType>(ColumnOf(subjectType));
}
