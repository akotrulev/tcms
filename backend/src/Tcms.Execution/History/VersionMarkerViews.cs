using Tcms.Http.Contract;

namespace Tcms.Execution.History;

/// <summary>The one rendering of a case's or a suite's version marks. An author who cannot be named is null.</summary>
internal static class VersionMarkerViews
{
    public static async Task<IReadOnlyList<VersionMarker>> OfAsync(
        ExecutionPeople people, Guid companyId, IReadOnlyList<VersionMark> marks, CancellationToken cancellationToken)
    {
        var authors = await people.ResolveAsync(
            companyId, [.. marks.Select(mark => mark.AuthorId).OfType<Guid>().Distinct()], cancellationToken);
        return [.. marks.Select(mark => new VersionMarker(authors[mark.AuthorId], mark.ChangeComment, mark.OccurredAt, mark.VersionNo))];
    }
}
