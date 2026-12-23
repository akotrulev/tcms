using Tcms.Http.Contract;

namespace Tcms.IntegrationTests.Acceptance.Findings;

/// <summary>
/// The issues of TD2's project <c>FI</c> these tests read, all in the cut release, under the keys the project gave:
/// <paramref name="Story"/> (<c>FI-12</c>) with its task <paramref name="Task"/> (<c>FI-13</c>), the bug <paramref name="Bug"/>
/// (<c>FI-14</c>) and <paramref name="Receipt"/> (<c>FI-16</c>).
/// </summary>
public sealed record ReadFindingShop(string Story, string Task, string Bug, string Receipt);

/// <summary>TD2's <c>F1</c> to <c>F4</c> as recorded, in that order, so their numbers are 1 to 4.</summary>
public sealed record ReadFindingFour(Finding One, Finding Two, Finding Three, Finding Four);

/// <summary>What a <c>FindingMark</c> on another page says of its finding.</summary>
public sealed record ReadFindingMarked(
    Guid Id, Guid ReleaseId, int Number, string Title, FindingKind Kind, FindingStatus Status, string? IssueKey)
{
    public static IReadOnlyList<ReadFindingMarked> Of(IReadOnlyList<FindingMark> marks)
    {
        ArgumentNullException.ThrowIfNull(marks);
        return marks
            .Select(mark => new ReadFindingMarked(
                mark.Id, mark.ReleaseId, mark.Number, mark.Title, mark.Kind, mark.Status, mark.IssueKey))
            .ToList();
    }
}
