using AttachmentView = Tcms.Http.Contract.Attachment;

namespace Tcms.Documentation.Attachments;

/// <summary>What a page file write came to — the Java <c>DocPageAttachmentService.Outcome</c>.</summary>
internal abstract record PageFileWrite : IWriteOutcome
{
    private PageFileWrite()
    {
    }

    public string Name => GetType().Name.ToLowerInvariant();

    internal sealed record NotFound : PageFileWrite;

    internal sealed record Forbidden : PageFileWrite;

    /// <summary>Image blocks of the page still show the file.</summary>
    internal sealed record InUse(long Blocks) : PageFileWrite;

    internal sealed record Attached(AttachmentView File) : PageFileWrite;

    internal sealed record Deleted : PageFileWrite;
}
