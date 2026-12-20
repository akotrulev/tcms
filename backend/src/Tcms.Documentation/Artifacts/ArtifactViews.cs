using Tcms.Http;
using Tcms.Http.Contract;
using Tcms.Project;
using Tcms.Tenancy;
using ArtifactRow = Tcms.Documentation.Persistence.Artifact;
using ArtifactView = Tcms.Http.Contract.Artifact;
using AttachmentRow = Tcms.Storage.Persistence.Attachment;

namespace Tcms.Documentation.Artifacts;

/// <summary>Register rows as the API serves them — the Java <c>ArtifactView.of</c>, with the files and the people it needs.</summary>
internal sealed class ArtifactViews(ArtifactFiles files, IPeopleDirectory people, ICompanyContext companyContext)
{
    /// <summary>In the order given; <c>Inherited</c> marks a project row read from inside a plan.</summary>
    public async Task<IReadOnlyList<ArtifactView>> RenderAsync(
        Guid projectId, IReadOnlyList<(ArtifactRow Row, bool Inherited)> rows, CancellationToken cancellationToken)
    {
        var blobs = await files.ForArtifactsAsync([.. rows.Select(entry => entry.Row)], cancellationToken);
        var updaters = await people.ResolveAsync(
            companyContext.CompanyId ?? throw new CompanyContextMissingException(),
            [.. rows.Select(entry => entry.Row.UpdatedBy).OfType<Guid>().Distinct()],
            cancellationToken);
        return
        [
            .. rows.Select(entry => Of(
                projectId, entry.Row, blobs.GetValueOrDefault(entry.Row.Id), entry.Inherited, Updater(entry.Row, updaters))),
        ];
    }

    /// <summary>One row of the project's own register.</summary>
    public async Task<ArtifactView> RenderAsync(Guid projectId, ArtifactRow row, CancellationToken cancellationToken) =>
        (await RenderAsync(projectId, [(row, false)], cancellationToken))[0];

    /// <summary>
    /// A file is served by the register's own route, a pinned report by the reports route (which costs <c>project:contribute</c>), a link by
    /// its address, and a page reference by no url at all.
    /// </summary>
    internal static string? Url(Guid projectId, ArtifactRow artifact, bool hasFile)
    {
        if (hasFile)
        {
            return $"/api/v1/projects/{projectId:D}/artifacts/{artifact.Id:D}/content";
        }

        return artifact.ReportArtifactId is { } report
            ? $"/api/v1/projects/{projectId:D}/reports/artifacts/{report:D}/content"
            : artifact.ExternalUrl;
    }

    /// <summary>
    /// The contract requires <c>updatedBy</c>, and every writer of the column sets it. A row naming nobody was made past them, and is
    /// refused rather than served with a person invented here.
    /// </summary>
    private static UserRef Updater(ArtifactRow row, IReadOnlyDictionary<Guid, UserRef> updaters) =>
        row.UpdatedBy is { } id && updaters.TryGetValue(id, out var updater)
            ? updater
            : throw new InvalidOperationException($"Artifact {row.Id} names no account as its last writer.");

    private static ArtifactView Of(Guid projectId, ArtifactRow row, AttachmentRow? file, bool inherited, UserRef updater) =>
        new(
            category: row.Category,
            description: row.Description,
            docPageId: row.DocPageId,
            filename: file?.Filename,
            id: row.Id,
            inherited: inherited,
            kind: ContractEnum.Parse<ArtifactKind>(row.Kind),
            scope: ContractEnum.Parse<ArtifactScope>(row.Scope),
            sizeBytes: file?.SizeBytes,
            status: ContractEnum.Parse<ArtifactStatus>(row.Status),
            supersededById: row.SupersededById,
            title: row.Title,
            updatedAt: Instant.Of(row.UpdatedAt),
            updatedBy: updater,
            url: Url(projectId, row, file is not null),
            writeOnce: row.WriteOnce);
}
