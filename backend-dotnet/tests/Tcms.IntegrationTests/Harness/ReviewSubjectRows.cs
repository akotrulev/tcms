using System.Collections;
using Tcms.Project;

namespace Tcms.IntegrationTests.Harness;

/// <summary>
/// One test row per <see cref="ReviewSubjectType"/> member, computed from the enum, each carrying the category of the
/// plan that ports its directory (plan 026 §3). A member added with no plan named here fails the source, naming it — the
/// edit to a module that cannot see any implementation is what fails.
/// </summary>
public sealed class ReviewSubjectRows : IEnumerable<TestCaseData>
{
    private static readonly Dictionary<ReviewSubjectType, string> PortedBy = new()
    {
        [ReviewSubjectType.Case] = "Awaits-027",
        [ReviewSubjectType.Suite] = "Awaits-027",
        [ReviewSubjectType.Plan] = "Awaits-028",
        [ReviewSubjectType.Doc] = "Awaits-029",
    };

    public IEnumerator<TestCaseData> GetEnumerator() =>
        Enum.GetValues<ReviewSubjectType>()
            .Select(type => new TestCaseData(type).SetCategory(
                PortedBy.TryGetValue(type, out var category)
                    ? category
                    : throw new InvalidOperationException(
                        $"ReviewSubjectType.{type} has no directory plan; add a directory in the module that owns its table, and its row here.")))
            .GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
