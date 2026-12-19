namespace Tcms.Documentation.Persistence;

/// <remarks>
/// One factory per target kind, so a row carries exactly the columns <c>ck_doc_link_target</c> asks of its kind. Only
/// <c>Relationship</c> ever changes: a link that silently pointed elsewhere would be worse than one withdrawn and remade.
/// </remarks>
public sealed partial class DocLink
{
    public static DocLink ToBlock(
        Guid id, Guid companyId, string sourceType, Guid sourceId, Guid blockId, string relationship, Guid creatorId, DateTimeOffset now)
    {
        var link = Of(id, companyId, sourceType, sourceId, DocLinkTargetKinds.DocBlock, relationship, creatorId, now);
        link.TargetBlockId = blockId;
        return link;
    }

    /// <summary>A range of lines, or a whole file when both bounds are null, pinned to a commit.</summary>
    public static DocLink ToGit(
        Guid id,
        Guid companyId,
        string sourceType,
        Guid sourceId,
        string repo,
        string path,
        int? lineStart,
        int? lineEnd,
        string commitSha,
        string relationship,
        Guid creatorId,
        DateTimeOffset now)
    {
        var link = Of(id, companyId, sourceType, sourceId, DocLinkTargetKinds.ExternalGit, relationship, creatorId, now);
        link.ExternalRepo = repo;
        link.ExternalPath = path;
        link.ExternalLineStart = lineStart;
        link.ExternalLineEnd = lineEnd;
        link.ExternalCommitSha = commitSha;
        return link;
    }

    public static DocLink ToUrl(
        Guid id, Guid companyId, string sourceType, Guid sourceId, string url, string relationship, Guid creatorId, DateTimeOffset now)
    {
        var link = Of(id, companyId, sourceType, sourceId, DocLinkTargetKinds.ExternalUrl, relationship, creatorId, now);
        link.ExternalUrl = url;
        return link;
    }

    /// <summary>A tracker issue, known by (provider, host, id). No key and no title: the one moves, the other is per viewer.</summary>
    public static DocLink ToIssue(
        Guid id,
        Guid companyId,
        string sourceType,
        Guid sourceId,
        string provider,
        string host,
        string issueId,
        string url,
        string relationship,
        Guid creatorId,
        DateTimeOffset now)
    {
        var link = Of(id, companyId, sourceType, sourceId, DocLinkTargetKinds.ExternalIssue, relationship, creatorId, now);
        link.ExternalProvider = provider;
        link.ExternalHost = host;
        link.ExternalIssueId = issueId;
        link.ExternalUrl = url;
        return link;
    }

    /// <summary>False, and nothing stamped, when the link already says <paramref name="relationship"/>.</summary>
    public bool Relabel(string relationship, Guid actorId, DateTimeOffset now)
    {
        if (Relationship == relationship)
        {
            return false;
        }

        Relationship = relationship;
        UpdatedAt = now.UtcDateTime;
        UpdatedBy = actorId;
        return true;
    }

    private static DocLink Of(
        Guid id, Guid companyId, string sourceType, Guid sourceId, string targetKind, string relationship, Guid creatorId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            CompanyId = companyId,
            SourceType = sourceType,
            SourceId = sourceId,
            TargetKind = targetKind,
            Relationship = relationship,
            CreatedAt = now.UtcDateTime,
            CreatedBy = creatorId,
        };
}
