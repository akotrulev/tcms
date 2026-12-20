using Contract = Tcms.Http.Contract;

namespace Tcms.Project;

/// <summary>
/// What each <see cref="ReviewSubjectType"/> stands for — its column value and its noun. The Java enum carried
/// these as members; a C# enum cannot.
/// </summary>
public static class ReviewSubjectTypes
{
    /// <summary>The one project-scope key every review write costs, whatever the subject: a verdict, a comment, a resolution, an assignment.</summary>
    public const string WritePermission = "project:contribute";

    /// <summary>The value <c>review.subject_type</c> stores.</summary>
    public static string ColumnOf(ReviewSubjectType subjectType) => subjectType switch
    {
        ReviewSubjectType.Case => "CASE",
        ReviewSubjectType.Suite => "SUITE",
        ReviewSubjectType.Plan => "PLAN",
        ReviewSubjectType.Doc => "DOC",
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
