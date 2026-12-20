using Tcms.Http.Contract;
using Tcms.Storage;

namespace Tcms.Repository.Attachments;

/// <summary>What an attach or a remove did (the Java <c>CaseAttachmentService.Outcome</c>), sealed so the endpoint's mapping is exhaustive.</summary>
internal abstract record AttachmentWrite
{
    private AttachmentWrite()
    {
    }

    /// <summary>Unreachable project, a case that is not in it, or no such attachment on it: one bodiless 404.</summary>
    public sealed record NotFound : AttachmentWrite;

    /// <summary>Reachable, and <c>project:contribute</c> is not held.</summary>
    public sealed record Forbidden : AttachmentWrite;

    /// <summary>Field name to message, for the form to land on its input.</summary>
    public sealed record Invalid(string Field, string Message) : AttachmentWrite;

    /// <summary>Attached, already rendered, so the uploader is named inside the service's transaction.</summary>
    public sealed record Attached(Attachment File) : AttachmentWrite;

    public sealed record Deleted : AttachmentWrite;

    public string Name => GetType().Name.ToLowerInvariant();
}

/// <summary>The bytes of one attachment, with what the response needs to describe them. The caller disposes <see cref="Blob"/>.</summary>
internal sealed record AttachmentDownload(string Filename, string ContentType, StoredBlob Blob);
