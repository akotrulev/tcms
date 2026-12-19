using System.Collections;
using Tcms.Project;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One test row per <see cref="ReviewSubjectType"/> member, computed from the enum, each carrying the category of the
/// plan that ports its directory until that plan has (plan 026 §3). A member added with no entry here fails the source,
/// naming it — the edit to a module that cannot see any implementation is what fails. Case and suite carry none since plan
/// 027 registered their directories, plan none since plan 028's Q1, and document none since plan 029's Q1.
/// </summary>
public sealed class ReviewSubjectRows : IEnumerable<TestCaseData>
{
    private static readonly Dictionary<ReviewSubjectType, string?> AwaitedFrom = new()
    {
        [ReviewSubjectType.Case] = null,
        [ReviewSubjectType.Suite] = null,
        [ReviewSubjectType.Plan] = null,
        [ReviewSubjectType.Doc] = null,
    };

    public IEnumerator<TestCaseData> GetEnumerator() =>
        Enum.GetValues<ReviewSubjectType>()
            .Select(Row)
            .GetEnumerator();

    private static TestCaseData Row(ReviewSubjectType type)
    {
        var row = new TestCaseData(type);
        return AwaitedFrom.TryGetValue(type, out var category)
            ? category is null ? row : row.SetCategory(category)
            : throw new InvalidOperationException(
                $"ReviewSubjectType.{type} has no directory plan; add a directory in the module that owns its table, and its row here.");
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
